using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.OutputCaching;
using CustomCharInfo.server.Filters;
using CustomCharInfo.server.Models.DTOs;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/compatibility")]
    public class CompatibilityController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CompatibilityController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<IActionResult> GetReports([FromQuery] string moveset1, [FromQuery] string moveset2)
        {
            var movesetId1 = await MovesetLookup.ResolveMovesetIdAsync(_context, moveset1);
            var movesetId2 = await MovesetLookup.ResolveMovesetIdAsync(_context, moveset2);
            if (movesetId1 == null || movesetId2 == null)
                return NotFound("One or both movesets do not exist.");

            var (lo, hi) = movesetId1 < movesetId2
                ? (movesetId1.Value, movesetId2.Value)
                : (movesetId2.Value, movesetId1.Value);

            var reports = await _context.CompatibilityReports
                .Where(r => r.MovesetId1 == lo && r.MovesetId2 == hi)
                .ToListAsync();

            var userId = _userManager.GetUserId(User);
            var userReport = userId != null
                ? reports.FirstOrDefault(r => r.UserId == userId)
                : null;

            return Ok(new
            {
                CompatibleCount = reports.Count(r => r.IsCompatible),
                IncompatibleCount = reports.Count(r => !r.IsCompatible),
                UserVote = userReport == null ? (bool?)null : userReport.IsCompatible
            });
        }

        // Returns all pairs that involve moveset, with vote counts per partner
        [HttpGet("summary")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<IActionResult> GetSummaryForMoveset([FromQuery] string moveset)
        {
            var movesetId = await MovesetLookup.ResolveMovesetIdAsync(_context, moveset);
            if (movesetId == null)
                return NotFound("Moveset does not exist.");

            var reports = await _context.CompatibilityReports
                .Where(r => r.MovesetId1 == movesetId || r.MovesetId2 == movesetId)
                .ToListAsync();

            var result = reports
                .GroupBy(r => r.MovesetId1 == movesetId ? r.MovesetId2 : r.MovesetId1)
                .Select(g => new
                {
                    MovesetId = g.Key,
                    CompatibleCount = g.Count(r => r.IsCompatible),
                    IncompatibleCount = g.Count(r => !r.IsCompatible)
                });

            return Ok(result);
        }

        private const int MaxPredictMovesets = 10;
        private const int MaxPredictMovesetsPost = 50;
        private const int MaxBatchReportMovesets = 25;
        private static readonly string[] SeverityOrder = { "compatible", "warning", "predicted-incompat", "incompatible" };

        // N-way predicted compatibility, ported from CompatibilityCheckPage.vue's runCheck
        [HttpGet("predict")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public-heavy")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<IActionResult> PredictCompatibility([FromQuery] string movesets, [FromQuery] bool dionysus = false)
        {
            if (string.IsNullOrWhiteSpace(movesets))
                return BadRequest("movesets is required.");

            var tokens = movesets.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return await PredictAsync(tokens, MaxPredictMovesets, dionysus);
        }

        [HttpPost("predict")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public-heavy")]
        [ApiExplorerSettings(GroupName = "public")]
        [SkipPublicCacheEviction]
        public async Task<IActionResult> PredictCompatibilityBatch([FromBody] PredictRequestDto dto)
        {
            return await PredictAsync(dto?.Tokens() ?? new List<string>(), MaxPredictMovesetsPost, dto?.Dionysus ?? false);
        }

        private async Task<IActionResult> PredictAsync(IReadOnlyList<string> tokens, int maxMovesets, bool dionysus)
        {
            if (tokens.Count < 2)
                return BadRequest("At least two movesets are required.");
            if (tokens.Count > maxMovesets)
                return BadRequest($"At most {maxMovesets} movesets are allowed per request.");

            var ids = new List<int>();
            foreach (var token in tokens)
            {
                var resolved = await MovesetLookup.ResolveMovesetIdAsync(_context, token);
                if (resolved == null)
                    return NotFound($"Moveset '{token}' does not exist.");
                ids.Add(resolved.Value);
            }
            if (ids.Distinct().Count() != ids.Count)
                return BadRequest("Duplicate movesets in request.");

            var movesetRows = await _context.Movesets
                .Where(m => ids.Contains(m.MovesetId))
                .Select(m => new
                {
                    m.MovesetId,
                    m.SlottedId,
                    m.SlotsStart,
                    m.SlotsEnd,
                    m.IsSlottable,
                    m.DionysusMode,
                    m.VanillaCharInternalName,
                    m.HasGlobalOpff,
                    Constants = m.MovesetConstants
                        .Select(mc => new { mc.Value, mc.Kind })
                        .ToList(),
                    Hooks = m.MovesetHooks
                        .Select(mh => new
                        {
                            mh.HookId,
                            mh.Hook.HookableStatusId,
                            mh.Hook.Offset,
                            mh.Hook.Description,
                            mh.Edition,
                            mh.SlotHookUnderDionysus,
                            mh.Method,
                            mh.Hook.VtableSlotId,
                            mh.Hook.VanillaCharInternalName,
                            mh.Hook.ArticleId,
                            SlotName = mh.Hook.VtableSlot != null ? mh.Hook.VtableSlot.Name : null,
                            Kind = mh.Hook.ArticleId != null
                                ? mh.Hook.Article!.VanillaCharInternalName + "_" + mh.Hook.Article.ArticleName
                                : mh.Hook.VanillaCharInternalName
                        })
                        .ToList(),
                    Articles = m.MovesetArticles
                        .Select(ma => new { ma.ArticleId, Name = ma.Article.VanillaCharInternalName + "_" + ma.Article.ArticleName, ma.ModdedName, ma.Edition })
                        .ToList()
                })
                .ToListAsync();

            // Check each moveset only as one release
            var movesetData = movesetRows
                .Select(m =>
                {
                    bool isDionysus = m.DionysusMode == DionysusModes.DionysusOnly
                        || (dionysus && m.DionysusMode == DionysusModes.Both);
                    int otherEdition = isDionysus ? Editions.NonDionysusOnly : Editions.DionysusOnly;
                    return new
                    {
                        m.MovesetId,
                        m.SlottedId,
                        m.SlotsStart,
                        m.SlotsEnd,
                        m.IsSlottable,
                        m.VanillaCharInternalName,
                        m.HasGlobalOpff,
                        m.Constants,
                        IsDionysus = isDionysus,
                        RequiresDionysus = m.DionysusMode == DionysusModes.DionysusOnly,
                        Hooks = m.Hooks
                            .Where(h => h.Edition != otherEdition)
                            .Select(h => new
                            {
                                h.HookId,
                                h.HookableStatusId,
                                h.Offset,
                                h.Description,
                                h.VtableSlotId,
                                h.VanillaCharInternalName,
                                h.ArticleId,
                                h.SlotName,
                                h.Kind,
                                IsPerCostume = h.Method == HookMethods.SmashlineCostume || (isDionysus && h.SlotHookUnderDionysus)
                            })
                            .ToList(),
                        Articles = m.Articles
                            .Where(x => x.Edition != otherEdition)
                            .Select(x => new { x.ArticleId, x.Name, x.ModdedName })
                            .ToList()
                    };
                })
                .ToList();
            var byId = movesetData.ToDictionary(m => m.MovesetId);
            static string EditionName(bool isDionysus) => isDionysus ? "dionysus" : "non-dionysus";

            static bool SlotsOverlap(int? aStart, int? aEnd, int? bStart, int? bEnd)
            {
                int aS = aStart ?? 0, aE = aEnd ?? 0, bS = bStart ?? 0, bE = bEnd ?? 0;
                if (aS == 0 && aE == 0 && bS == 0 && bE == 0) return false;
                return aS <= bE && bS <= aE;
            }

            int SeverityRank(string s) => Array.IndexOf(SeverityOrder, s);

            static int Strictness(int hookableStatusId) => hookableStatusId switch
            {
                HookableStatuses.OnlyOnce => 2,
                HookableStatuses.MoreThanOnce => 0,
                _ => 1,
            };

            var pairs = new List<object>();
            var overallSeverity = "compatible";

            for (int i = 0; i < ids.Count; i++)
            {
                for (int j = i + 1; j < ids.Count; j++)
                {
                    var a = byId[ids[i]];
                    var b = byId[ids[j]];

                    var pairSeverity = "compatible";
                    void Escalate(string sev)
                    {
                        if (SeverityRank(sev) > SeverityRank(pairSeverity)) pairSeverity = sev;
                    }

                    var conflictingHookIds = new List<int>();
                    var conflictingHooks = new List<object>();
                    foreach (var hookA in a.Hooks)
                    {
                        var hookB = b.Hooks.FirstOrDefault(h => h.HookId == hookA.HookId)
                            ?? b.Hooks.FirstOrDefault(h => hookA.VtableSlotId != null
                                && h.VtableSlotId == hookA.VtableSlotId
                                && h.VanillaCharInternalName == hookA.VanillaCharInternalName
                                && h.ArticleId == hookA.ArticleId);
                        if (hookB == null) continue;
                        if (hookA.IsPerCostume && hookB.IsPerCostume) continue;

                        bool perCostumeClash = hookA.IsPerCostume || hookB.IsPerCostume;
                        int statusId = Strictness(hookB.HookableStatusId) > Strictness(hookA.HookableStatusId)
                            ? hookB.HookableStatusId
                            : hookA.HookableStatusId;

                        conflictingHookIds.Add(hookA.HookId);
                        if (hookB.HookId != hookA.HookId) conflictingHookIds.Add(hookB.HookId);
                        conflictingHooks.Add(new
                        {
                            hookA.HookId,
                            OtherHookId = hookB.HookId != hookA.HookId ? (int?)hookB.HookId : null,
                            Offset = hookA.Offset ?? hookB.Offset,
                            hookA.Kind,
                            hookA.SlotName,
                            hookA.Description,
                            HookableStatusId = statusId,
                            SlotHookClash = perCostumeClash
                        });

                        if (perCostumeClash)
                            Escalate("incompatible");
                        else if (statusId == HookableStatuses.MoreThanOnce)
                            Escalate("warning");
                        else if (statusId == HookableStatuses.OnlyOnce)
                            Escalate("incompatible");
                        else
                            Escalate("predicted-incompat");
                    }

                    var conflictingArticleIds = new List<int>();
                    bool sameChar = a.VanillaCharInternalName == b.VanillaCharInternalName;
                    bool bothNonDionysus = !a.IsDionysus && !b.IsDionysus;
                    bool slotsOverlap = bothNonDionysus && SlotsOverlap(a.SlotsStart, a.SlotsEnd, b.SlotsStart, b.SlotsEnd);
                    var sameNameArticleIds = new List<int>();
                    foreach (var artA in a.Articles)
                    {
                        if (!bothNonDionysus)
                        {
                            // Sharing a vanilla article is fine for Dionysus releases
                            // Two Dionysus releases on one base need different modded article names
                            if (a.IsDionysus && b.IsDionysus && sameChar
                                && b.Articles.Any(x => string.Equals(x.ModdedName, artA.ModdedName, StringComparison.OrdinalIgnoreCase)))
                            {
                                conflictingArticleIds.Add(artA.ArticleId);
                                sameNameArticleIds.Add(artA.ArticleId);
                                Escalate("incompatible");
                            }
                            continue;
                        }
                        if (!b.Articles.Any(x => x.ArticleId == artA.ArticleId)) continue;
                        if (sameChar)
                        {
                            conflictingArticleIds.Add(artA.ArticleId);
                            Escalate("incompatible");
                        }
                        else if (slotsOverlap)
                        {
                            conflictingArticleIds.Add(artA.ArticleId);
                            Escalate("warning");
                        }
                    }

                    string? slotConflict = null;
                    if (sameChar && slotsOverlap && !(a.IsSlottable && b.IsSlottable))
                    {
                        slotConflict = !a.IsSlottable && !b.IsSlottable ? "fixed" : "reslot";
                        Escalate(slotConflict == "fixed" ? "incompatible" : "warning");
                    }

                    // Two movesets on the same global constant can change each other's values or run code at the wrong time
                    // The same number under two kinds is two different constants
                    var conflictingConstants = a.Constants
                        .Where(c => b.Constants.Any(x => x.Kind == c.Kind && x.Value == c.Value))
                        .OrderBy(c => OffsetFormat.ToLong(c.Value))
                        .ThenBy(c => c.Kind)
                        .Select(c => new { c.Value, c.Kind })
                        .ToList();
                    if (conflictingConstants.Count > 0)
                        Escalate("warning");

                    // Two global OPFFs can clash if not configured properly
                    int opffCount = (a.HasGlobalOpff == true ? 1 : 0) + (b.HasGlobalOpff == true ? 1 : 0);
                    string? globalOpff = opffCount == 2 ? "both" : opffCount == 1 ? "one" : null;
                    if (opffCount == 2)
                        Escalate("warning");

                    pairs.Add(new
                    {
                        Moveset1 = new { MovesetId = a.MovesetId, a.SlottedId },
                        Moveset2 = new { MovesetId = b.MovesetId, b.SlottedId },
                        Severity = pairSeverity,
                        Edition1 = EditionName(a.IsDionysus),
                        Edition2 = EditionName(b.IsDionysus),
                        RequiresDionysus = dionysus
                            ? new List<int>()
                            : new[] { a, b }.Where(m => m.RequiresDionysus).Select(m => m.MovesetId).ToList(),
                        ConflictingHookIds = conflictingHookIds.Distinct().ToList(),
                        ConflictingArticleIds = conflictingArticleIds,
                        ConflictingHooks = conflictingHooks,
                        ConflictingArticles = a.Articles
                            .Where(x => conflictingArticleIds.Contains(x.ArticleId))
                            .Select(x => new { x.ArticleId, x.Name, SameModdedName = sameNameArticleIds.Contains(x.ArticleId) })
                            .ToList(),
                        SlotConflict = slotConflict,
                        ConflictingConstants = conflictingConstants,
                        GlobalOpff = globalOpff
                    });

                    if (SeverityRank(pairSeverity) > SeverityRank(overallSeverity))
                        overallSeverity = pairSeverity;
                }
            }

            return Ok(new { Pairs = pairs, OverallSeverity = overallSeverity, Dionysus = dionysus });
        }

        // Every pair with at least one vote
        [HttpGet("admin/pairs")]
        [Authorize]
        public async Task<IActionResult> GetVotedPairs()
        {
            var requester = await _userManager.GetRequesterAsync(_context, User);
            if (!requester.IsAdmin()) return Forbid();

            var reports = await _context.CompatibilityReports.AsNoTracking().ToListAsync();
            var movesets = await _context.Movesets
                .AsNoTracking()
                .Select(m => new { m.MovesetId, m.ModdedCharName, m.Subtitle, m.SlottedId })
                .ToDictionaryAsync(m => m.MovesetId);
            var voterIds = reports.Select(r => r.UserId).Distinct().ToList();
            var userNames = await _context.Users
                .Where(u => voterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.UserName);

            object Voters(IEnumerable<CompatibilityReport> votes) => votes
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new
                {
                    UserName = userNames.GetValueOrDefault(r.UserId) ?? "(deleted user)",
                    r.CreatedAt
                })
                .ToList();

            object Describe(int id) => movesets.TryGetValue(id, out var m)
                ? new { MovesetId = id, Name = m.ModdedCharName, m.Subtitle, m.SlottedId }
                : new { MovesetId = id, Name = $"#{id}", Subtitle = (string?)null, SlottedId = (string?)null };

            var pairs = reports
                .GroupBy(r => (Lo: Math.Min(r.MovesetId1, r.MovesetId2), Hi: Math.Max(r.MovesetId1, r.MovesetId2)))
                .Select(g => new
                {
                    Moveset1 = Describe(g.Key.Lo),
                    Moveset2 = Describe(g.Key.Hi),
                    CompatibleCount = g.Count(r => r.IsCompatible),
                    IncompatibleCount = g.Count(r => !r.IsCompatible),
                    CompatibleVotes = Voters(g.Where(r => r.IsCompatible)),
                    IncompatibleVotes = Voters(g.Where(r => !r.IsCompatible))
                })
                .OrderByDescending(p => p.CompatibleCount + p.IncompatibleCount)
                .ThenByDescending(p => p.IncompatibleCount)
                .ToList();

            return Ok(pairs);
        }

        // Clears a pair's not compatible votes
        [HttpDelete("admin/pairs")]
        [Authorize]
        public async Task<IActionResult> RemoveIncompatibleVotes([FromQuery] string moveset1, [FromQuery] string moveset2)
        {
            var requester = await _userManager.GetRequesterAsync(_context, User);
            if (!requester.IsAdmin()) return Forbid();

            var id1 = await MovesetLookup.ResolveMovesetIdAsync(_context, moveset1);
            var id2 = await MovesetLookup.ResolveMovesetIdAsync(_context, moveset2);
            if (id1 == null || id2 == null)
                return NotFound("One or both movesets do not exist.");

            var votes = await _context.CompatibilityReports
                .Where(r => !r.IsCompatible
                    && ((r.MovesetId1 == id1 && r.MovesetId2 == id2) || (r.MovesetId1 == id2 && r.MovesetId2 == id1)))
                .ToListAsync();
            _context.CompatibilityReports.RemoveRange(votes);
            await _context.SaveChangesAsync();

            return Ok(new { Removed = votes.Count });
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> SubmitReport([FromBody] CompatibilityReportDto dto)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Unauthorized();

            if (dto.MovesetId1 == dto.MovesetId2)
                return BadRequest("A moveset cannot be compared against itself.");

            var (lo, hi) = dto.MovesetId1 < dto.MovesetId2
                ? (dto.MovesetId1, dto.MovesetId2)
                : (dto.MovesetId2, dto.MovesetId1);

            var existingMovesetCount = await _context.Movesets
                .CountAsync(m => m.MovesetId == lo || m.MovesetId == hi);
            if (existingMovesetCount != 2)
                return NotFound("One or both movesets do not exist.");

            var existing = await _context.CompatibilityReports
                .FirstOrDefaultAsync(r => r.MovesetId1 == lo && r.MovesetId2 == hi && r.UserId == userId);

            if (existing != null)
            {
                if (existing.IsCompatible == dto.IsCompatible)
                {
                    _context.CompatibilityReports.Remove(existing);
                }
                else
                {
                    existing.IsCompatible = dto.IsCompatible;
                    existing.CreatedAt = DateTime.UtcNow;
                }
            }
            else
            {
                _context.CompatibilityReports.Add(new CompatibilityReport
                {
                    MovesetId1 = lo,
                    MovesetId2 = hi,
                    UserId = userId,
                    IsCompatible = dto.IsCompatible,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();

            var reports = await _context.CompatibilityReports
                .Where(r => r.MovesetId1 == lo && r.MovesetId2 == hi)
                .ToListAsync();

            var userReport = reports.FirstOrDefault(r => r.UserId == userId);

            return Ok(new
            {
                CompatibleCount = reports.Count(r => r.IsCompatible),
                IncompatibleCount = reports.Count(r => !r.IsCompatible),
                UserVote = userReport == null ? (bool?)null : userReport.IsCompatible
            });
        }

        // Marks every pair in a group of movesets compatible for the caller.
        // Compatible only: a group that runs together proves each pair works, but a crash does not say which pair is at fault.
        // Upserts rather than toggles, so re-submitting a group never removes an existing vote.
        [HttpPost("batch")]
        [Authorize]
        public async Task<IActionResult> SubmitBatchCompatible([FromBody] BatchCompatibilityReportDto dto)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null) return Unauthorized();

            var ids = dto?.MovesetIds ?? new List<int>();
            if (ids.Count < 2)
                return BadRequest("At least two movesets are required.");
            if (ids.Count > MaxBatchReportMovesets)
                return BadRequest($"At most {MaxBatchReportMovesets} movesets are allowed per request.");
            if (ids.Distinct().Count() != ids.Count)
                return BadRequest("Duplicate movesets in request.");

            var existingCount = await _context.Movesets.CountAsync(m => ids.Contains(m.MovesetId));
            if (existingCount != ids.Count)
                return NotFound("One or more movesets do not exist.");

            var existingReports = await _context.CompatibilityReports
                .Where(r => r.UserId == userId && ids.Contains(r.MovesetId1) && ids.Contains(r.MovesetId2))
                .ToListAsync();
            var byPair = existingReports.ToDictionary(r => (r.MovesetId1, r.MovesetId2));

            var now = DateTime.UtcNow;
            int created = 0, updated = 0;
            var sorted = ids.OrderBy(id => id).ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                for (int j = i + 1; j < sorted.Count; j++)
                {
                    var key = (sorted[i], sorted[j]);
                    if (byPair.TryGetValue(key, out var existing))
                    {
                        if (existing.IsCompatible) continue;
                        existing.IsCompatible = true;
                        existing.CreatedAt = now;
                        updated++;
                    }
                    else
                    {
                        _context.CompatibilityReports.Add(new CompatibilityReport
                        {
                            MovesetId1 = key.Item1,
                            MovesetId2 = key.Item2,
                            UserId = userId,
                            IsCompatible = true,
                            CreatedAt = now
                        });
                        created++;
                    }
                }
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                PairCount = sorted.Count * (sorted.Count - 1) / 2,
                Created = created,
                Updated = updated
            });
        }
    }

    public class BatchCompatibilityReportDto
    {
        public List<int> MovesetIds { get; set; } = new();
    }

    public class CompatibilityReportDto
    {
        public int MovesetId1 { get; set; }
        public int MovesetId2 { get; set; }
        public bool IsCompatible { get; set; }
    }
}
