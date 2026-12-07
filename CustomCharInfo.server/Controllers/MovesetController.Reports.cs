// Read-only export shapes: the slot grid and the wide report. Routes stay under api/movesets.
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.OutputCaching;

namespace CustomCharInfo.server.Controllers
{
    public partial class MovesetController
    {
        [HttpGet("slot-grid")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult> GetSlotGrid()
        {
            
            var rows = await _context.Movesets
                .AsNoTracking()
                .Select(m => new
                {
                    m.MovesetId,
                    m.ModdedCharName,
                    m.Subtitle,
                    m.VanillaCharInternalName,
                    VanillaDisplayName = m.VanillaChar != null ? m.VanillaChar.DisplayName : m.VanillaCharInternalName,
                    SlotsStart = m.SlotsStart ?? 0,
                    SlotsEnd = m.SlotsEnd ?? 0,
                    m.IsSlottable,
                    m.DionysusMode,
                    m.DionysusSlotCount,
                    IsPrivate = m.PrivateMoveset == true,
                    LatestState = _context.ActionLogs
                        .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == m.MovesetId)
                        .OrderByDescending(a => a.CreatedAt)
                        .Select(a => (int?)a.AcceptanceStateId)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var result = rows
                .Where(m => m.LatestState == null || !AcceptanceStates.Blocked.Contains(m.LatestState.Value))
                .GroupBy(m => new { m.VanillaCharInternalName, m.VanillaDisplayName })
                .OrderBy(g => g.Key.VanillaDisplayName)
                .Select(g => new
                {
                    VanillaChar = g.Key.VanillaCharInternalName,
                    DisplayName = g.Key.VanillaDisplayName,
                    Movesets = g
                        .OrderBy(m => m.SlotsStart)
                        .Select(m => new
                        {
                            m.MovesetId,
                            Name = m.IsPrivate ? "???" : m.ModdedCharName,
                            Subtitle = m.IsPrivate ? null : m.Subtitle,
                            m.SlotsStart,
                            m.SlotsEnd,
                            m.IsSlottable,
                            m.DionysusMode,
                            m.DionysusSlotCount,
                            m.IsPrivate
                        })
                        .ToList()
                })
                .ToList();

            return Ok(result);
        }

        [HttpGet("report")]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public-heavy")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<IEnumerable<object>>> GetMovesetsReport([FromQuery] bool includeHidden = false)
        {
            var user = await _userManager.GetRequesterSummaryAsync(_context, User);

            var seeAll = user?.IsAdmin == true && includeHidden;
            var userModderId = user?.ModderId;

            var query = _context.Movesets
                .AsNoTracking()
                .Include(m => m.ReleaseState)
                .Include(m => m.MovesetModders)
                    .ThenInclude(mm => mm.Modder)
                        .ThenInclude(md => md.User)
                .Include(m => m.MovesetArticles)
                    .ThenInclude(ma => ma.Article)
                .Include(m => m.MovesetHooks)
                    .ThenInclude(mh => mh.Hook)
                .Select(m => new
                {
                    Moveset = m,

                    LatestLog = _context.ActionLogs
                        .Where(a => a.ItemTypeId == ItemTypes.Moveset && a.ItemId == m.MovesetId)
                        .OrderByDescending(a => a.CreatedAt)
                        .FirstOrDefault(),

                    IsOwner = userModderId != null &&
                        (m.MovesetModders.Any(mm => mm.ModderId == userModderId)
                         || m.MovesetEditors.Any(me => me.ModderId == userModderId))
                })
                .AsQueryable();

            if (!seeAll)
            {
                query = query.Where(x =>
                    x.LatestLog == null ||
                    !AcceptanceStates.Blocked.Contains(x.LatestLog.AcceptanceStateId) ||
                    x.IsOwner
                );
            }

            var movesets = await query
                // Privacy
                .OrderBy(x => x.Moveset.PrivateModder == true)
                .ThenBy(x =>
                    x.Moveset.PrivateModder == true
                        ? null
                        : x.Moveset.MovesetModders
                            .OrderBy(mm => mm.SortOrder)
                            .Select(mm => mm.Modder.Name.ToLower())
                            .FirstOrDefault()
                )
                // Release date
                .ThenBy(x => x.Moveset.ReleaseDate == null)
                .ThenBy(x => x.Moveset.ReleaseDate)
                // Select
                .Select(x => new
                {
                    // Modders
                    Modders =
                        x.Moveset.PrivateModder == true
                            ? "???"
                            : string.Join(", ",
                                x.Moveset.MovesetModders
                                    .OrderBy(mm => mm.SortOrder)
                                    .Select(mm => mm.Modder.Name)
                            ),

                    // Main info
                    ModdedCharName =
                        x.Moveset.PrivateMoveset == true
                            ? "???"
                            : x.Moveset.ModdedCharName,

                    Subtitle =
                        x.Moveset.PrivateMoveset == true
                            ? null
                            : x.Moveset.Subtitle,

                    VanillaCharName = x.Moveset.VanillaCharInternalName,

                    SlottedId =
                        x.Moveset.PrivateMoveset == true
                            ? "???"
                            : x.Moveset.SlottedId,

                    ReplacementId =
                        x.Moveset.PrivateMoveset == true
                            ? "???"
                            : x.Moveset.ReplacementId,

                    // Null for a Dionysus-only moveset, takes no slots of its base character
                    SlotsRange = x.Moveset.DionysusMode == DionysusModes.DionysusOnly
                        ? null
                        : $"c{x.Moveset.SlotsStart:D2}-c{x.Moveset.SlotsEnd:D2}",
                    IsSlottable = x.Moveset.IsSlottable,
                    x.Moveset.DionysusMode,
                    x.Moveset.DionysusSlotCount,
                    ReleaseState = x.Moveset.ReleaseState.ReleaseStateName,

                    // Flags
                    HasGlobalOpff = x.Moveset.HasGlobalOpff,
                    HasCharacterOpff = x.Moveset.HasCharacterOpff,
                    HasAgentInit = x.Moveset.HasAgentInit,
                    HasGlobalOnLinePre = x.Moveset.HasGlobalOnLinePre,
                    HasGlobalOnLineEnd = x.Moveset.HasGlobalOnLineEnd,

                    // Articles
                    Articles = x.Moveset.MovesetArticles.Select(ma => new
                    {
                        Original = $"{ma.Article.VanillaCharInternalName}_{ma.Article.ArticleName}",
                        Cloned = x.Moveset.PrivateMoveset == true ? "???" : ma.ModdedName,
                        ma.Edition
                    }),

                    // Hooks
                    Hooks = x.Moveset.MovesetHooks.Select(mh => new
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
                        mh.Hook.Description,
                        Usage = x.Moveset.PrivateMoveset == true ? "???" : mh.Description,
                        mh.Edition,
                        mh.SlotHookUnderDionysus,
                        mh.Method
                    })
                })
                .ToListAsync();

            return Ok(movesets);
        }
    }
}
