using CustomCharInfo.server.Data;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/constants")]
    public class ConstantsController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        public ConstantsController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        [EnableCors("PublicApi")]
        [EnableRateLimiting("public")]
        [ApiExplorerSettings(GroupName = "public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<List<ConstantUseDto>>> GetConstants()
        {
            var user = await _userManager.GetRequesterSummaryAsync(_context, User);
            var seeAll = user?.IsAdmin == true;
            var modderId = user?.ModderId;
            var blocked = ActionLogQueries.BlockedMovesetIds(_context);

            var rows = await _context.MovesetConstants
                .AsNoTracking()
                .Where(c => seeAll
                    || (modderId != null
                        && (c.Moveset.MovesetModders.Any(mm => mm.ModderId == modderId)
                            || c.Moveset.MovesetEditors.Any(me => me.ModderId == modderId)))
                    || (c.Moveset.PrivateMoveset != true && !blocked.Contains(c.MovesetId)))
                .Select(c => new ConstantUseDto
                {
                    Value = c.Value,
                    Kind = c.Kind,
                    Description = c.Description,
                    MovesetId = c.MovesetId,
                    ModdedCharName = c.Moveset.ModdedCharName,
                    SlottedId = c.Moveset.SlottedId
                })
                .ToListAsync();

            return Ok(rows
                .OrderBy(r => OffsetFormat.ToLong(r.Value))
                .ThenBy(r => r.Kind)
                .ThenBy(r => r.ModdedCharName)
                .ToList());
        }
    }
}
