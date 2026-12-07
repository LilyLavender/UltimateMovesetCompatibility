using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Helpers
{
    // Builds the field-by-field diff stored on a moveset edit's ActionLog.
    // Runs against the entity before it is mutated, comparing it to the incoming DTO,
    // and resolves ids to names so admins read a series name rather than its number.
    public static class MovesetDiffBuilder
    {
        // credits is the request's credited modders as MovesetCredits.FromDto read them; moveset.MovesetModders needs Roles loaded.
        // constants and gallery are the request's validated lists, or null when the request leaves them unchanged.
        public static async Task<string?> BuildAsync(AppDbContext context, Moveset moveset, CreateMovesetDto dto, List<CreditSpec> credits, List<MovesetConstant>? constants = null, List<MovesetMedia>? gallery = null)
        {
            var creditIds = credits.Select(c => c.ModderId).ToHashSet();

            // Batch lookups for human-readable diff values
            var allModderIds = moveset.MovesetModders.Select(m => m.ModderId)
                .Concat(creditIds)
                .Concat(moveset.MovesetEditors.Select(e => e.ModderId))
                .Concat((dto.Editors ?? new()).Select(e => e.ModderId))
                .Distinct().ToList();
            var allDepIds = moveset.MovesetDependencies.Select(d => d.DependencyId)
                .Concat(dto.DependencyIds ?? new()).Distinct().ToList();
            var allSeriesIds = new[] { moveset.SeriesId, (int?)dto.SeriesId }
                .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
            var allReleaseIds = new[] { moveset.ReleaseStateId, (int?)dto.ReleaseStateId }
                .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
            var allVanillaNames = new[] { moveset.VanillaCharInternalName, dto.VanillaCharInternalName }
                .Where(x => x != null).Distinct().ToList();
            var allHookIds = moveset.MovesetHooks.Select(h => h.HookId)
                .Concat((dto.Hooks ?? new()).Select(h => h.HookId)).Distinct().ToList();
            var allArticleIds = moveset.MovesetArticles.Select(a => a.ArticleId)
                .Concat((dto.Articles ?? new()).Select(a => a.ArticleId)).Distinct().ToList();

            var modderNameMap = await context.Modders
                .Where(m => allModderIds.Contains(m.ModderId))
                .ToDictionaryAsync(m => m.ModderId, m => m.Name ?? m.ModderId.ToString());
            var roleNameMap = await context.ContributionRoles
                .ToDictionaryAsync(r => r.ContributionRoleId, r => r.Name);
            string ModderName(int id) => modderNameMap.TryGetValue(id, out var n) ? n : id.ToString();
            var depNameMap = await context.Dependencies
                .Where(d => allDepIds.Contains(d.DependencyId))
                .ToDictionaryAsync(d => d.DependencyId, d => d.Name);
            var seriesNameMap = await context.Series
                .Where(s => allSeriesIds.Contains(s.SeriesId))
                .ToDictionaryAsync(s => s.SeriesId, s => s.SeriesName);
            var releaseStateNameMap = await context.ReleaseStates
                .Where(rs => allReleaseIds.Contains(rs.ReleaseStateId))
                .ToDictionaryAsync(rs => rs.ReleaseStateId, rs => rs.ReleaseStateName);
            var vanillaNameMap = await context.VanillaChars
                .Where(vc => allVanillaNames.Contains(vc.VanillaCharInternalName))
                .ToDictionaryAsync(vc => vc.VanillaCharInternalName, vc => vc.DisplayName);
            var hookRows = await context.Hooks
                .Where(h => allHookIds.Contains(h.HookId))
                .Select(h => new
                {
                    h.HookId,
                    h.Offset,
                    h.Description,
                    SlotName = h.VtableSlot != null ? h.VtableSlot.Name : null,
                    Kind = h.ArticleId != null ? h.Article!.VanillaCharInternalName + "_" + h.Article.ArticleName : h.VanillaCharInternalName
                })
                .ToListAsync();
            var hookLabelMap = hookRows.ToDictionary(h => h.HookId, h => $"{HookVtables.Describe(h.Offset, h.Kind, h.SlotName)} ({h.Description})");
            var articleLabelMap = await context.Articles
                .Where(a => allArticleIds.Contains(a.ArticleId))
                .ToDictionaryAsync(a => a.ArticleId, a => $"{a.VanillaCharInternalName}_{a.ArticleName}");

            string ResolveInt(Dictionary<int, string> map, int? key) =>
                key.HasValue && map.TryGetValue(key.Value, out var v) ? v : key?.ToString() ?? "";
            string ResolveStr(Dictionary<string, string> map, string? key) =>
                key != null && map.TryGetValue(key, out var v) ? v : key ?? "";

            // Snapshot before mutation for diff
            var snap = new
            {
                moveset.ModdedCharName,
                VanillaChar   = ResolveStr(vanillaNameMap, moveset.VanillaCharInternalName),
                Series        = ResolveInt(seriesNameMap, moveset.SeriesId),
                moveset.SlottedId, moveset.ReplacementId, moveset.SlotsStart, moveset.SlotsEnd,
                moveset.IsSlottable, moveset.DionysusMode, moveset.DionysusSlotCount,
                Availability  = ResolveInt(releaseStateNameMap, moveset.ReleaseStateId),
                moveset.HasGlobalOpff, moveset.HasCharacterOpff,
                moveset.HasAgentInit, moveset.HasGlobalOnLinePre, moveset.HasGlobalOnLineEnd,
                moveset.ModPageUrl, moveset.GamebananaWipId, moveset.ThumbhImageUrl,
                moveset.MovesetHeroImageUrl, moveset.BackgroundColor, moveset.ModsWikiLink,
                ReleaseDate   = moveset.ReleaseDate?.ToString("yyyy-MM-dd"),
                moveset.ModpackName, moveset.SourceCode, moveset.PrivateMoveset, moveset.PrivateModder,
                moveset.IsJokeMoveset, moveset.Subtitle,
                Modders       = string.Join(", ", moveset.MovesetModders
                    .Select(m => MovesetCredits.Label(ModderName(m.ModderId), m.Roles.Select(r => r.ContributionRoleId), m.ShowOnCard, roleNameMap))
                    .OrderBy(x => x)),
                Editors       = string.Join(", ", moveset.MovesetEditors
                    .Select(e => EditorLabel(modderNameMap, e.ModderId, e.FullAccess))
                    .OrderBy(x => x)),
                Dependencies  = string.Join(", ", moveset.MovesetDependencies
                    .Select(d => depNameMap.TryGetValue(d.DependencyId, out var n) ? n : d.DependencyId.ToString())
                    .OrderBy(x => x)),
                Hooks         = string.Join(", ", moveset.MovesetHooks
                    .Select(h => (hookLabelMap.TryGetValue(h.HookId, out var l) ? $"{l}: {h.Description}" : h.Description) + MovesetDionysus.DiffSuffix(h.Edition, h.SlotHookUnderDionysus) + HookVtables.MethodSuffix(h.Method))
                    .OrderBy(x => x)),
                Articles      = string.Join(", ", moveset.MovesetArticles
                    .Select(a => (articleLabelMap.TryGetValue(a.ArticleId, out var l) ? $"{l} as {a.ModdedName}" : a.ModdedName) + MovesetDionysus.DiffSuffix(a.Edition))
                    .OrderBy(x => x)),
                Constants     = MovesetConstants.Describe(moveset.MovesetConstants),
                Gallery       = MovesetGallery.Describe(moveset.MovesetMedia),
                GalleryEdited = gallery != null && !MovesetGallery.SameContent(moveset.MovesetMedia, gallery),
            };

            var newModders = string.Join(", ", credits
                .Select(c => MovesetCredits.Label(ModderName(c.ModderId), c.RoleIds, c.ShowOnCard, roleNameMap))
                .OrderBy(x => x));
            var newEditors = string.Join(", ", (dto.Editors ?? new())
                .Where(e => !creditIds.Contains(e.ModderId))
                .Select(e => EditorLabel(modderNameMap, e.ModderId, e.FullAccess))
                .OrderBy(x => x));
            var newDeps = string.Join(", ", (dto.DependencyIds ?? new())
                .Select(did => depNameMap.TryGetValue(did, out var n) ? n : did.ToString())
                .OrderBy(x => x));
            var newHooks = string.Join(", ", (dto.Hooks ?? new())
                .Select(h => (hookLabelMap.TryGetValue(h.HookId, out var l) ? $"{l}: {h.Description}" : h.Description) + MovesetDionysus.DiffSuffix(h.Edition, h.SlotHookUnderDionysus) + HookVtables.MethodSuffix(h.Method))
                .OrderBy(x => x));
            var newArticles = string.Join(", ", (dto.Articles ?? new())
                .Select(a => (articleLabelMap.TryGetValue(a.ArticleId, out var l) ? $"{l} as {a.ModdedName}" : a.ModdedName) + MovesetDionysus.DiffSuffix(a.Edition))
                .OrderBy(x => x));

            var diff = DiffHelper.Build(new (string, object?, object?)[]
            {
                ("Name",            snap.ModdedCharName,    dto.ModdedCharName),
                ("VanillaChar",     snap.VanillaChar,       ResolveStr(vanillaNameMap, dto.VanillaCharInternalName)),
                ("Series",          snap.Series,            ResolveInt(seriesNameMap, dto.SeriesId)),
                ("SlottedId",       snap.SlottedId,         dto.SlottedId),
                ("ReplacementId",   snap.ReplacementId,     dto.ReplacementId),
                ("SlotsStart",      snap.SlotsStart,        dto.SlotsStart),
                ("SlotsEnd",        snap.SlotsEnd,          dto.SlotsEnd),
                ("Slottable",       snap.IsSlottable,       dto.IsSlottable ?? true),
                ("Dionysus",        DionysusModes.Name(snap.DionysusMode), DionysusModes.Name(dto.DionysusMode ?? DionysusModes.NonDionysusOnly)),
                ("DionysusCostumes", snap.DionysusSlotCount, dto.DionysusSlotCount),
                ("Availability",    snap.Availability,      ResolveInt(releaseStateNameMap, dto.ReleaseStateId)),
                ("GlobalOPFF",      snap.HasGlobalOpff,     dto.HasGlobalOpff),
                ("CharacterOPFF",   snap.HasCharacterOpff,  dto.HasCharacterOpff),
                ("AgentInit",       snap.HasAgentInit,      dto.HasAgentInit),
                ("GlobalOnLinePre", snap.HasGlobalOnLinePre, dto.HasGlobalOnLinePre),
                ("GlobalOnLineEnd", snap.HasGlobalOnLineEnd, dto.HasGlobalOnLineEnd),
                ("ModPage",         snap.ModPageUrl,        dto.ModPageUrl),
                ("GBWip",           snap.GamebananaWipId,   dto.GamebananaWipId),
                ("Thumbnail",       snap.ThumbhImageUrl,    dto.ThumbhImageUrl),
                ("HeroImage",       snap.MovesetHeroImageUrl, dto.MovesetHeroImageUrl),
                ("BgColor",         snap.BackgroundColor,   dto.BackgroundColor),
                ("ModsWiki",        snap.ModsWikiLink,      dto.ModsWikiLink),
                ("ReleaseDate",     snap.ReleaseDate,       dto.ReleaseDate?.ToString("yyyy-MM-dd")),
                ("Modpack",         snap.ModpackName,       dto.ModpackName),
                ("SourceCode",      snap.SourceCode,        dto.SourceCode),
                ("Private",         snap.PrivateMoveset,    dto.PrivateMoveset),
                ("PrivateModder",   snap.PrivateModder,     dto.PrivateModder),
                ("JokeMoveset",     snap.IsJokeMoveset,     dto.IsJokeMoveset),
                ("Subtitle",        snap.Subtitle,          dto.Subtitle),
                ("Modders",         snap.Modders,           newModders),
                ("Editors",         snap.Editors,           newEditors),
                ("Dependencies",    snap.Dependencies,      newDeps),
                ("Hooks",           snap.Hooks,             newHooks),
                ("Articles",        snap.Articles,          newArticles),
                ("Constants",       snap.Constants,         constants == null ? snap.Constants : MovesetConstants.Describe(constants)),
                ("Gallery",         snap.Gallery,           !snap.GalleryEdited ? snap.Gallery : MovesetGallery.Describe(gallery!) == snap.Gallery ? $"{snap.Gallery} (edited)" : MovesetGallery.Describe(gallery!)),
            });

            return diff;
        }

        private static string EditorLabel(Dictionary<int, string> modderNameMap, int modderId, bool fullAccess) =>
            $"{(modderNameMap.TryGetValue(modderId, out var n) ? n : modderId.ToString())} ({(fullAccess ? "full" : "partial")})";
    }
}
