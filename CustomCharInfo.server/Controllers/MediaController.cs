using CustomCharInfo.server.Data;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/media")]
    public class MediaController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        public MediaController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private IQueryable<MovesetMedia> PublicMedia()
        {
            var blocked = ActionLogQueries.BlockedMovesetIds(_context);
            return _context.MovesetMedia
                .AsNoTracking()
                .Where(m => m.Moveset.PrivateMoveset != true && !blocked.Contains(m.MovesetId));
        }

        private static IQueryable<MediaPickDto> Project(IQueryable<MovesetMedia> media) =>
            media.Select(m => new MediaPickDto
            {
                MovesetMediaId = m.MovesetMediaId,
                Kind = m.Kind,
                Url = m.Url,
                Description = m.Description,
                IsPick = m.IsPick,
                MovesetId = m.MovesetId,
                SlottedId = m.Moveset.SlottedId,
                ModdedCharName = m.Moveset.ModdedCharName,
                Subtitle = m.Moveset.Subtitle,
                ModderIds = m.Moveset.MovesetModders
                    .Where(mm => mm.ShowOnCard)
                    .OrderBy(mm => mm.ModderId)
                    .Select(mm => mm.ModderId)
                    .ToList()
            });

        [HttpGet("admin")]
        [Authorize]
        public async Task<ActionResult<List<MediaPickDto>>> GetAllMedia()
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            return Ok(await Project(PublicMedia()
                .OrderBy(m => m.Moveset.ModdedCharName)
                .ThenBy(m => m.MovesetId)
                .ThenBy(m => m.SortOrder))
                .ToListAsync());
        }

        [HttpPost("set-picks")]
        [Authorize]
        public async Task<IActionResult> SetPicks([FromBody] SetMediaPicksDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            var ids = (dto?.MediaIds ?? new()).Distinct().ToList();
            var known = await _context.MovesetMedia.CountAsync(m => ids.Contains(m.MovesetMediaId));
            if (known != ids.Count)
                return NotFound("One or more gallery items do not exist.");

            var affected = await _context.MovesetMedia
                .Where(m => m.IsPick || ids.Contains(m.MovesetMediaId))
                .ToListAsync();
            foreach (var media in affected)
                media.IsPick = ids.Contains(media.MovesetMediaId);
            await _context.SaveChangesAsync();

            return Ok(new { MediaIds = ids });
        }

        [HttpGet("picks")]
        [EnableRateLimiting("public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<ActionResult<List<MediaPickDto>>> GetPicks()
        {
            return Ok(await Project(PublicMedia()
                .Where(m => m.IsPick)
                .OrderBy(m => m.MovesetMediaId))
                .ToListAsync());
        }
    }
}
