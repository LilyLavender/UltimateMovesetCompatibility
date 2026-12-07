using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CustomCharInfo.server.Filters;
using CustomCharInfo.server.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace CustomCharInfo.server.Controllers
{
    public partial class MovesetController
    {
        // Counts a load of a moveset page
        [HttpPost("{idOrSlottedId}/view")]
        [EnableRateLimiting("public")]
        [SkipPublicCacheEviction]
        public async Task<IActionResult> RecordView(string idOrSlottedId)
        {
            var now = DateTime.UtcNow;
            var lowered = idOrSlottedId.ToLower();
            var query = int.TryParse(idOrSlottedId, out var movesetId)
                ? _context.Movesets.Where(m => m.MovesetId == movesetId)
                : _context.Movesets.Where(m => m.SlottedId.ToLower() == lowered);

            var updated = await query.ExecuteUpdateAsync(s => s
                .SetProperty(m => m.ViewCount, m => m.ViewCount + 1)
                .SetProperty(m => m.LastViewedAt, now));

            if (updated == 0) return NotFound();

            if (_gameBanana != null)
            {
                var id = await query.Select(m => m.MovesetId).FirstAsync();
                await _gameBanana.RefreshIfDueAsync(id);
            }

            return NoContent();
        }

        [Authorize]
        [HttpGet("admin/views")]
        public async Task<IActionResult> GetViewCounts()
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin())
                return Forbid();

            var rows = await _context.Movesets
                .AsNoTracking()
                .OrderByDescending(m => m.ViewCount)
                .ThenBy(m => m.ModdedCharName)
                .Select(m => new
                {
                    m.MovesetId,
                    Name = m.ModdedCharName,
                    m.Subtitle,
                    m.SlottedId,
                    m.ViewCount,
                    m.LastViewedAt,
                    LikeCount = _context.MovesetLikes.Count(ml => ml.MovesetId == m.MovesetId)
                })
                .ToListAsync();

            return Ok(rows);
        }
    }
}
