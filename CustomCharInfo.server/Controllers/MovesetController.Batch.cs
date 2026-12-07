using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Filters;
using CustomCharInfo.server.Models.DTOs;

namespace CustomCharInfo.server.Controllers
{
    public partial class MovesetController
    {
        private const int MaxBatchKeys = 100;
        private const string Redacted = "???";
        private static readonly Regex GamebananaModId = new(@"gamebanana\.com/mods/(\d+)(?=[/?#]|$)", RegexOptions.IgnoreCase);

        [HttpPost("batch")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public-heavy")]
        [ApiExplorerSettings(GroupName = "public")]
        [SkipPublicCacheEviction]
        public async Task<IActionResult> GetMovesetsBatch([FromBody] MovesetBatchDto dto)
        {
            var ids = (dto?.Ids ?? new()).Distinct().ToList();
            var slottedIds = (dto?.SlottedIds ?? new())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var gamebananaIds = (dto?.GamebananaIds ?? new()).Distinct().ToList();

            var keyCount = ids.Count + slottedIds.Count + gamebananaIds.Count;
            if (keyCount == 0)
                return BadRequest("Give at least one id, SlottedId, or GameBanana id.");
            if (keyCount > MaxBatchKeys)
                return BadRequest($"At most {MaxBatchKeys} keys are allowed per request.");

            // Resolve SlottedIds and GameBanana ids to moveset ids
            var lowered = slottedIds.Select(s => s.ToLower()).ToList();
            var bySlotted = (await _context.Movesets
                    .AsNoTracking()
                    .Where(m => lowered.Contains(m.SlottedId.ToLower()))
                    .Select(m => new { m.MovesetId, m.SlottedId })
                    .ToListAsync())
                .GroupBy(m => m.SlottedId.ToLower())
                .ToDictionary(g => g.Key, g => g.Select(m => m.MovesetId).ToList());

            var byGamebanana = new Dictionary<int, List<int>>();
            if (gamebananaIds.Count > 0)
            {
                var pages = await _context.Movesets
                    .AsNoTracking()
                    .Where(m => m.ModPageUrl != null && m.ModPageUrl.ToLower().Contains("gamebanana.com/mods/"))
                    .Select(m => new { m.MovesetId, m.ModPageUrl })
                    .ToListAsync();
                foreach (var page in pages)
                {
                    var match = GamebananaModId.Match(page.ModPageUrl!);
                    if (!match.Success || !int.TryParse(match.Groups[1].Value, out var modId)) continue;
                    if (!gamebananaIds.Contains(modId)) continue;
                    if (!byGamebanana.TryGetValue(modId, out var list)) byGamebanana[modId] = list = new();
                    list.Add(page.MovesetId);
                }
            }

            var wanted = ids
                .Concat(bySlotted.Values.SelectMany(v => v))
                .Concat(byGamebanana.Values.SelectMany(v => v))
                .ToHashSet();

            // List query applies visibility and redaction
            var rows = (await ListMovesetsAsync(
                    null, null, null, null, null, null, null, null, null, null, 1, int.MaxValue, false, null, wanted))
                .ToList();
            static object? Read(object row, string name) => row.GetType().GetProperty(name)!.GetValue(row);
            var visible = rows.ToDictionary(r => (int)Read(r, "MovesetId")!);
            // List nulls a hidden moveset's hook list, which marks the rows this caller may not see into
            var redacted = visible
                .Where(kv => (bool?)Read(kv.Value, "PrivateMoveset") == true && Read(kv.Value, "HookIds") == null)
                .Select(kv => kv.Key)
                .ToHashSet();

            var visibleIds = visible.Keys.ToList();
            var extras = await _context.Movesets
                .AsNoTracking()
                .Where(m => visibleIds.Contains(m.MovesetId))
                .Select(m => new
                {
                    m.MovesetId,
                    m.SlottedId,
                    m.ReplacementId,
                    m.SlotsStart,
                    m.SlotsEnd,
                    m.DionysusMode,
                    m.DionysusSlotCount,
                    m.ModPageUrl,
                    m.HasGlobalOpff,
                    Dependencies = m.MovesetDependencies
                        .Select(md => new { md.DependencyId, md.Dependency.Name, md.Dependency.DownloadLink })
                        .ToList(),
                    Hooks = m.MovesetHooks
                        .OrderBy(mh => mh.SortOrder)
                        .Select(mh => new
                        {
                            mh.HookId,
                            mh.Hook.Offset,
                            Vtable = mh.Hook.VtableSlotId == null ? null : new HookVtableDto
                            {
                                VtableSlotId = mh.Hook.VtableSlot!.VtableSlotId,
                                Target = mh.Hook.VtableSlot.Target,
                                SlotIndex = mh.Hook.VtableSlot.SlotIndex,
                                SlotName = mh.Hook.VtableSlot.Name,
                                VanillaCharInternalName = mh.Hook.VanillaCharInternalName,
                                ArticleId = mh.Hook.ArticleId,
                                Kind = mh.Hook.ArticleId == null
                                    ? mh.Hook.VanillaCharInternalName!
                                    : mh.Hook.Article!.VanillaCharInternalName + "_" + mh.Hook.Article.ArticleName
                            },
                            mh.Hook.HookableStatusId,
                            mh.Edition,
                            mh.SlotHookUnderDionysus,
                            mh.Method
                        })
                        .ToList(),
                    Constants = m.MovesetConstants
                        .OrderBy(mc => mc.SortOrder)
                        .Select(mc => new { mc.Value, mc.Kind, mc.Description })
                        .ToList(),
                    Articles = m.MovesetArticles
                        .OrderBy(ma => ma.SortOrder)
                        .Select(ma => new
                        {
                            ma.ArticleId,
                            ma.Article.VanillaCharInternalName,
                            ma.Article.ArticleName,
                            ma.ModdedName,
                            ma.Edition
                        })
                        .ToList()
                })
                .ToDictionaryAsync(m => m.MovesetId);

            bool Usable(int id, bool byNumericId) => visible.ContainsKey(id) && (byNumericId || !redacted.Contains(id));

            var returned = ids.Where(id => Usable(id, true))
                .Concat(bySlotted.Values.SelectMany(v => v).Where(id => Usable(id, false)))
                .Concat(byGamebanana.Values.SelectMany(v => v).Where(id => Usable(id, false)))
                .Distinct()
                .ToList();

            var movesets = returned.Select(id =>
            {
                var row = visible[id];
                var extra = extras[id];
                var hidden = redacted.Contains(id);
                var result = row.GetType().GetProperties().ToDictionary(
                    p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..],
                    p => p.GetValue(row));
                result["slottedId"] = hidden ? Redacted : extra.SlottedId;
                result["replacementId"] = hidden ? Redacted : extra.ReplacementId;
                result["slotsStart"] = extra.SlotsStart;
                result["slotsEnd"] = extra.SlotsEnd;
                result["dionysusMode"] = extra.DionysusMode;
                result["dionysusSlotCount"] = extra.DionysusSlotCount;
                result["modPageUrl"] = hidden ? null : extra.ModPageUrl;
                result["dependencies"] = hidden ? null : extra.Dependencies;
                result["hooks"] = hidden ? null : extra.Hooks;
                result["articles"] = hidden ? null : extra.Articles;
                result["constants"] = hidden ? null : extra.Constants;
                result["hasGlobalOpff"] = hidden ? null : extra.HasGlobalOpff;
                return result;
            }).ToList();

            return Ok(new
            {
                Movesets = movesets,
                NotFound = new
                {
                    Ids = ids.Where(id => !Usable(id, true)).ToList(),
                    SlottedIds = slottedIds
                        .Where(s => !bySlotted.TryGetValue(s.ToLower(), out var found) || !found.Any(id => Usable(id, false)))
                        .ToList(),
                    GamebananaIds = gamebananaIds
                        .Where(g => !byGamebanana.TryGetValue(g, out var found) || !found.Any(id => Usable(id, false)))
                        .ToList()
                }
            });
        }
    }
}
