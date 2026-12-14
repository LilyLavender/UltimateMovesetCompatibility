using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Services;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.OutputCaching;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/movesets")]
    public partial class MovesetController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        private readonly GameBananaUpdateService? _gameBanana;

        public MovesetController(AppDbContext context, UserManager<ApplicationUser> userManager, GameBananaUpdateService? gameBanana = null)
        {
            _context = context;
            _userManager = userManager;
            _gameBanana = gameBanana;
        }

        [HttpGet]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<IEnumerable<object>>> GetMovesets(
            [FromQuery] int? seriesId,
            [FromQuery] int? releaseStateId,
            [FromQuery] int? modderId,
            [FromQuery] string? sort,
            [FromQuery] bool? privateOnly,
            [FromQuery] bool? adminPickOnly,
            [FromQuery] bool? upcomingOnly,
            [FromQuery] bool? recentOnly,
            [FromQuery] bool? betaOnly,
            [FromQuery] string? likedByUserId = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = int.MaxValue,
            [FromQuery] bool includeHidden = false,
            [FromQuery] int? editorId = null,
            [FromQuery] bool? updatedOnly = null
        )
        {
            return Ok(await ListMovesetsAsync(
                seriesId, releaseStateId, modderId, sort, privateOnly, adminPickOnly, upcomingOnly, recentOnly,
                betaOnly, likedByUserId, page, pageSize, includeHidden, editorId, movesetIds: null, updatedOnly));
        }

        // Movesets whose mod page is the given GameBanana mod.
        [HttpGet("by-gamebanana/{modId:int}")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<IEnumerable<object>>> GetMovesetsByGamebanana(int modId)
        {
            var needle = "gamebanana.com/mods/" + modId;
            var candidates = await _context.Movesets
                .AsNoTracking()
                .Where(m => m.ModPageUrl != null && m.ModPageUrl.ToLower().Contains(needle))
                .Select(m => new { m.MovesetId, m.ModPageUrl })
                .ToListAsync();

            // Contains also accepts a longer id, so the exact id is confirmed here.
            var exact = new Regex(@"gamebanana\.com/mods/" + modId + @"(?=[/?#]|$)", RegexOptions.IgnoreCase);
            var movesetIds = candidates
                .Where(c => exact.IsMatch(c.ModPageUrl!))
                .Select(c => c.MovesetId)
                .ToHashSet();

            return Ok(await ListMovesetsAsync(
                null, null, null, null, null, null, null, null, null, null, 1, int.MaxValue, false, null, movesetIds));
        }

        // The list query behind GetMovesets and GetMovesetsByGamebanana. movesetIds restricts the rows before the other filters.
        private async Task<IEnumerable<object>> ListMovesetsAsync(
            int? seriesId, int? releaseStateId, int? modderId, string? sort, bool? privateOnly, bool? adminPickOnly,
            bool? upcomingOnly, bool? recentOnly, bool? betaOnly, string? likedByUserId, int page, int pageSize,
            bool includeHidden, int? editorId, HashSet<int>? movesetIds, bool? updatedOnly = null)
        {
            var user = await _userManager.GetRequesterSummaryAsync(_context, User);

            // Admins get the same view as a modder unless they ask for hidden content explicitly.
            bool seeAll = user?.IsAdmin == true && includeHidden;
            int? currentModderId = user?.ModderId;

            var query = _context.Movesets
                .AsNoTracking()
                .Include(m => m.Series)
                .Include(m => m.ReleaseState)
                .Include(m => m.MovesetModders)
                    .ThenInclude(mm => mm.Modder)
                        .ThenInclude(modder => modder.User)
                .Include(m => m.MovesetArticles)
                    .ThenInclude(ma => ma.Article)
                .Include(m => m.VanillaChar)
                .Select(m => new
                {
                    Moveset = m,

                    LatestLog = _context.ActionLogs
                        .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == m.MovesetId)
                        .OrderByDescending(a => a.CreatedAt)
                        .FirstOrDefault(),

                    // Credited modders and editors both count as owners for visibility.
                    IsOwner = currentModderId != null &&
                        (m.MovesetModders.Any(mm => mm.ModderId == currentModderId)
                         || m.MovesetEditors.Any(me => me.ModderId == currentModderId))
                })
                .AsQueryable();

            if (movesetIds != null)
                query = query.Where(x => movesetIds.Contains(x.Moveset.MovesetId));

            // Filters
            if (seriesId.HasValue)
            {
                query = query.Where(x => x.Moveset.SeriesId == seriesId);
                query = query.Where(x => x.Moveset.PrivateMoveset != true || x.IsOwner);
            }

            if (releaseStateId.HasValue)
                query = query.Where(x => x.Moveset.ReleaseStateId == releaseStateId);

            if (modderId.HasValue)
                query = query.Where(x =>
                    x.Moveset.MovesetModders.Any(mm => mm.ModderId == modderId));

            if (editorId.HasValue)
                query = query.Where(x =>
                    x.Moveset.MovesetEditors.Any(me => me.ModderId == editorId));

            if (!string.IsNullOrEmpty(likedByUserId))
                query = query.Where(x =>
                    _context.MovesetLikes.Any(ml => ml.MovesetId == x.Moveset.MovesetId && ml.UserId == likedByUserId));

            if (privateOnly.HasValue)
                query = query.Where(x => x.Moveset.PrivateMoveset == privateOnly.Value);

            if (adminPickOnly == true)
                query = query.Where(x => x.Moveset.AdminPick == true && x.Moveset.PrivateMoveset != true);

            // Home's "Recently updated" candidates. Month-after-release rule is applied by the client.
            if (updatedOnly == true)
                query = query.Where(x =>
                    x.Moveset.GameBananaUpdatedAt != null
                    && x.Moveset.ReleaseDate != null
                    && x.Moveset.PrivateMoveset != true);

            if (betaOnly == true)
                query = query.Where(x => x.Moveset.ReleaseStateId == ReleaseStates.OpenBeta);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            if (upcomingOnly == true)
                query = query.Where(x => x.Moveset.ReleaseDate > today);

            if (recentOnly == true)
                query = query.Where(x => x.Moveset.ReleaseDate <= today);

            // Visibility
            if (!seeAll)
            {
                query = query.Where(x =>
                    x.LatestLog == null
                    || !AcceptanceStates.Blocked.Contains(x.LatestLog.AcceptanceStateId)
                    || x.IsOwner
                );
            }

            // Sort
            query = sort switch
            {
                "releaseDate" => query
                    .OrderBy(x => x.Moveset.PrivateMoveset)
                    .ThenBy(x => x.Moveset.ReleaseDate == null)
                    .ThenByDescending(x => x.Moveset.ReleaseDate),

                "releaseDateAsc" => query
                    .OrderBy(x => x.Moveset.PrivateMoveset)
                    .ThenBy(x => x.Moveset.ReleaseDate == null)
                    .ThenBy(x => x.Moveset.ReleaseDate),

                "alpha" => query
                    .OrderBy(x => x.Moveset.PrivateMoveset)
                    .ThenBy(x => x.Moveset.PrivateMoveset == true
                        ? x.Moveset.MovesetModders
                            .OrderBy(mm => mm.SortOrder)
                            .Select(mm => mm.Modder.User.UserName ?? mm.Modder.Name)
                            .FirstOrDefault()
                        : x.Moveset.ModdedCharName),

                "popularity" => query
                    .OrderByDescending(x => _context.MovesetLikes.Count(ml => ml.MovesetId == x.Moveset.MovesetId))
                    .ThenBy(x => x.Moveset.ModdedCharName),

                _ => query
                    .OrderBy(x => x.Moveset.PrivateMoveset)
                    .ThenBy(x => x.Moveset.ModdedCharName)
            };

            // Projection
            var movesets = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Moveset.MovesetId,

                    ModdedCharName =
                        x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                            ? "???"
                            : x.Moveset.ModdedCharName,

                    SeriesIconUrl =
                        x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                            ? null
                            : x.Moveset.Series.SeriesIconUrl,

                    BackgroundColor = x.Moveset.BackgroundColor,

                    ThumbhImageUrl =
                        x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                            ? null
                            : x.Moveset.ThumbhImageUrl,

                    ReleaseState = x.Moveset.ReleaseState.ReleaseStateName,

                    Modders =
                        x.Moveset.PrivateModder == true && !(seeAll || x.IsOwner)
                            ? new List<string> { "???" }
                            : x.Moveset.MovesetModders
                                .Where(mm => mm.Modder.User == null || mm.Modder.User.Problematic != true)
                                .OrderBy(mm => mm.SortOrder)
                                .Select(mm => mm.Modder.User.UserName ?? mm.Modder.Name)
                                .ToList(),

                    // The card's creator line: only credits flagged ShowOnCard. Search and sort keep using Modders.
                    CardModders =
                        x.Moveset.PrivateModder == true && !(seeAll || x.IsOwner)
                            ? new List<string> { "???" }
                            : x.Moveset.MovesetModders
                                .Where(mm => mm.ShowOnCard && (mm.Modder.User == null || mm.Modder.User.Problematic != true))
                                .OrderBy(mm => mm.SortOrder)
                                .Select(mm => mm.Modder.User.UserName ?? mm.Modder.Name)
                                .ToList(),

                    // The filtered modder's roles on this moveset, so a profile can tally them from the same visible list.
                    ModderRoleIds = modderId.HasValue
                        ? x.Moveset.MovesetModders
                            .Where(mm => mm.ModderId == modderId)
                            .SelectMany(mm => mm.Roles.Select(r => r.ContributionRoleId))
                            .ToList()
                        : null,

                    x.Moveset.ReleaseDate,
                    x.Moveset.GameBananaUpdatedAt,
                    x.Moveset.AdminPick,
                    x.Moveset.UpcomingSortOrder,
                    x.Moveset.PrivateMoveset,
                    x.Moveset.IsJokeMoveset,

                    Subtitle =
                        x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                            ? null
                            : x.Moveset.Subtitle,

                    LikeCount = _context.MovesetLikes.Count(ml => ml.MovesetId == x.Moveset.MovesetId),

                    VanillaCharName = x.Moveset.VanillaCharInternalName,
                    VanillaCharDisplayName = x.Moveset.VanillaChar != null
                        ? x.Moveset.VanillaChar.DisplayName
                        : x.Moveset.VanillaCharInternalName,
                    SeriesName = x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                        ? null
                        : (x.Moveset.Series != null ? x.Moveset.Series.SeriesName : null),
                    // Null instead of empty when hidden, so a private moveset never matches a "has none" filter.
                    ArticleNames = x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                        ? null
                        : x.Moveset.MovesetArticles
                            .Select(ma => ma.Article.VanillaCharInternalName + "_" + ma.Article.ArticleName)
                            .ToList(),
                    HookIds = x.Moveset.PrivateMoveset == true && !(seeAll || x.IsOwner)
                        ? null
                        : x.Moveset.MovesetHooks.Select(mh => mh.HookId).ToList(),
                    HasSourceCode = x.Moveset.SourceCode != null && x.Moveset.SourceCode != "",
                    HasModsWikiLink = x.Moveset.ModsWikiLink != null && x.Moveset.ModsWikiLink != "",
                    IsSlottable = x.Moveset.IsSlottable,
                    x.Moveset.DionysusMode,
                    x.Moveset.DionysusSlotCount,
                })
                .ToListAsync();

            return movesets;
        }

        private const int MaxSearchResults = 20;

        // Minimal-shape autocomplete: SlottedId + MovesetId + name,
        // so results plug directly into compatibility/plugins/predict without a second lookup.
        [HttpGet("search")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public-heavy")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<IEnumerable<object>>> SearchMovesets([FromQuery] string q, [FromQuery] bool includeHidden = false)
        {
            if (string.IsNullOrWhiteSpace(q))
                return Ok(Array.Empty<object>());

            var user = await _userManager.GetRequesterSummaryAsync(_context, User);

            bool seeAll = user?.IsAdmin == true && includeHidden;
            int? currentModderId = user?.ModderId;
            var lowered = q.Trim().ToLower();

            var query = _context.Movesets
                .AsNoTracking()
                .Where(m => m.ModdedCharName.ToLower().Contains(lowered))
                .Select(m => new
                {
                    m.MovesetId,
                    m.SlottedId,
                    m.ModdedCharName,
                    m.PrivateMoveset,
                    IsOwner = currentModderId != null
                        && (m.MovesetModders.Any(mm => mm.ModderId == currentModderId)
                            || m.MovesetEditors.Any(me => me.ModderId == currentModderId)),
                    LatestLogState = _context.ActionLogs
                        .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == m.MovesetId)
                        .OrderByDescending(a => a.CreatedAt)
                        .Select(a => (int?)a.AcceptanceStateId)
                        .FirstOrDefault()
                });

            if (!seeAll)
            {
                query = query.Where(x =>
                    (x.PrivateMoveset != true || x.IsOwner)
                    && (x.LatestLogState == null || !AcceptanceStates.Blocked.Contains(x.LatestLogState.Value) || x.IsOwner));
            }

            var results = await query
                .OrderBy(x => x.ModdedCharName)
                .Take(MaxSearchResults)
                .Select(x => new { x.MovesetId, x.SlottedId, Name = x.ModdedCharName })
                .ToListAsync();

            return Ok(results);
        }

        [HttpGet("{idOrSlottedId}")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<MovesetDetailDto>> GetMoveset(string idOrSlottedId)
        {
            var user = await _userManager.GetRequesterSummaryAsync(_context, User);

            bool isNumericId = int.TryParse(idOrSlottedId, out int movesetId);
            var loweredSlottedId = idOrSlottedId.ToLower();

            var moveset = await _context.Movesets
                        .Where(m =>
                           isNumericId
                               ? m.MovesetId == movesetId
                               : m.SlottedId.ToLower() == loweredSlottedId
                        )
                .AsSplitQuery()
                .Select(MovesetDetailProjection.FromMoveset)
                .FirstOrDefaultAsync();

            if (moveset == null)
                return NotFound();

            // Sort MovesetModders
            moveset.MovesetModders = moveset.MovesetModders
                .OrderBy(mm => mm.SortOrder)
                .ToList();

            // Ownership: credited modders and editors both count.
            bool isCredited =
                user != null
                && user.ModderId != null
                && moveset.MovesetModders.Any(mm => mm.Modder.ModderId == user.ModderId);
            var editorEntry = user?.ModderId == null
                ? null
                : moveset.MovesetEditors?.FirstOrDefault(me => me.Modder.ModderId == user.ModderId);
            bool isOwner = isCredited || editorEntry != null;
            bool isAdmin = user?.IsAdmin == true;

            // Admins have full owner powers on every moveset.
            moveset.CanEdit = isOwner || isAdmin;
            moveset.CanManageMembers = isCredited || isAdmin || (editorEntry != null && editorEntry.FullAccess);
            if (!isOwner && !isAdmin)
                moveset.MovesetEditors = null;

            // Hide if private
            if ((bool)moveset.PrivateMoveset && !isAdmin && !isOwner)
                return NotFound();

            // Find latest log
            var latestLog = await _context.ActionLogs
                .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == moveset.MovesetId)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            
            // Enforce rules
            if (!isAdmin)
            {
                if (
                    latestLog != null
                    && AcceptanceStates.Blocked.Contains(latestLog.AcceptanceStateId)
                    && !isOwner
                )
                {
                    return Forbid();
                }
            }

            moveset.LikeCount = await _context.MovesetLikes.CountAsync(ml => ml.MovesetId == moveset.MovesetId);
            moveset.UserLiked = user != null && await _context.MovesetLikes.AnyAsync(ml => ml.MovesetId == moveset.MovesetId && ml.UserId == user.Id);

            return Ok(moveset);
        }
    }
}
