using CustomCharInfo.server.Data;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using CustomCharInfo.server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/funding")]
    public class FundingController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        public FundingController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private async Task<bool> IsAdminAsync()
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            return user.IsAdmin();
        }

        private static readonly object Disabled = new { Enabled = false };

        [HttpGet]
        [EnableRateLimiting("public")]
        [OutputCache(PolicyName = "Public")]
        public async Task<IActionResult> GetFunding()
        {
            var settings = await _context.FundingSettings.AsNoTracking().FirstOrDefaultAsync();
            if (settings?.StartMonth == null)
                return Ok(Disabled);

            var costs = await _context.FundingMonthlyCosts.AsNoTracking().ToListAsync();
            // Summed here bc SQLite can't sum decimals
            var total = (await _context.FundingEntries.AsNoTracking().Select(e => e.AmountUsd).ToListAsync()).Sum();

            var result = FundingCalculator.Calculate(
                settings.StartMonth.Value,
                costs.Select(c => (c.EffectiveMonth, c.AmountUsd)),
                total,
                DateOnly.FromDateTime(DateTime.UtcNow));
            if (result == null)
                return Ok(Disabled);

            return Ok(new
            {
                Enabled = true,
                settings.KofiUrl,
                Target = new { result.Target.Month, result.Target.Cost, result.Target.Covered },
                result.FundedThrough,
                Months = result.Months.Select(m => new { m.Month, m.Cost, m.Covered, m.Status })
            });
        }

        [HttpGet("admin/settings")]
        [Authorize]
        public async Task<IActionResult> GetSettings()
        {
            if (!await IsAdminAsync()) return Forbid();

            var settings = await _context.FundingSettings.AsNoTracking().FirstOrDefaultAsync();
            return Ok(new FundingSettingsDto { StartMonth = settings?.StartMonth, KofiUrl = settings?.KofiUrl });
        }

        [HttpPut("admin/settings")]
        [Authorize]
        public async Task<IActionResult> PutSettings([FromBody] FundingSettingsDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            var kofiUrl = string.IsNullOrWhiteSpace(dto.KofiUrl) ? null : dto.KofiUrl.Trim();
            if (kofiUrl != null && (kofiUrl.Length > 255 || !Uri.TryCreate(kofiUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
                return BadRequest("The Ko-fi link must be an https link of up to 255 characters.");

            var settings = await _context.FundingSettings.FirstOrDefaultAsync();
            if (settings == null)
            {
                settings = new FundingSettings { FundingSettingsId = FundingSettings.SingleId };
                _context.FundingSettings.Add(settings);
            }
            settings.StartMonth = dto.StartMonth is { } start ? FundingCalculator.FirstOfMonth(start) : null;
            settings.KofiUrl = kofiUrl;
            await _context.SaveChangesAsync();

            return Ok(new FundingSettingsDto { StartMonth = settings.StartMonth, KofiUrl = settings.KofiUrl });
        }

        [HttpGet("admin/costs")]
        [Authorize]
        public async Task<IActionResult> GetCosts()
        {
            if (!await IsAdminAsync()) return Forbid();

            return Ok(await _context.FundingMonthlyCosts
                .AsNoTracking()
                .OrderByDescending(c => c.EffectiveMonth)
                .ToListAsync());
        }

        [HttpPost("admin/costs")]
        [Authorize]
        public async Task<IActionResult> PostCost([FromBody] FundingCostDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            if (dto.AmountUsd <= 0 || decimal.Round(dto.AmountUsd, 2) != dto.AmountUsd)
                return BadRequest("The monthly cost must be above zero, in whole cents.");

            var month = FundingCalculator.FirstOfMonth(dto.EffectiveMonth);
            var cost = await _context.FundingMonthlyCosts.FirstOrDefaultAsync(c => c.EffectiveMonth == month);
            if (cost == null)
            {
                cost = new FundingMonthlyCost { EffectiveMonth = month };
                _context.FundingMonthlyCosts.Add(cost);
            }
            cost.AmountUsd = dto.AmountUsd;
            await _context.SaveChangesAsync();

            return Ok(cost);
        }

        [HttpDelete("admin/costs/{id}")]
        [Authorize]
        public async Task<IActionResult> DeleteCost(int id)
        {
            if (!await IsAdminAsync()) return Forbid();

            var cost = await _context.FundingMonthlyCosts.FindAsync(id);
            if (cost == null) return NotFound();

            _context.FundingMonthlyCosts.Remove(cost);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // Turns a modder profile's Supporter badge on/off
        [HttpPut("admin/supporters/{modderId}")]
        [Authorize]
        public async Task<IActionResult> PutSupporter(int modderId, [FromBody] SupporterDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            var modder = await _context.Modders.FindAsync(modderId);
            if (modder == null) return NotFound();

            modder.IsSupporter = dto.IsSupporter;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("admin/entries")]
        [Authorize]
        public async Task<IActionResult> GetEntries()
        {
            if (!await IsAdminAsync()) return Forbid();

            return Ok(await _context.FundingEntries
                .AsNoTracking()
                .OrderByDescending(e => e.ReceivedOn)
                .ThenByDescending(e => e.FundingEntryId)
                .ToListAsync());
        }

        private static string? ValidateEntry(FundingEntryDto dto, out string? note)
        {
            note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (dto.AmountUsd <= 0 || decimal.Round(dto.AmountUsd, 2) != dto.AmountUsd)
                return "The amount must be above zero, in whole cents.";
            if (note?.Length > 255)
                return "The note is longer than 255 characters.";
            return null;
        }

        [HttpPost("admin/entries")]
        [Authorize]
        public async Task<IActionResult> PostEntry([FromBody] FundingEntryDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin()) return Forbid();

            var error = ValidateEntry(dto, out var note);
            if (error != null) return BadRequest(error);

            var entry = new FundingEntry
            {
                ReceivedOn = dto.ReceivedOn,
                AmountUsd = dto.AmountUsd,
                Note = note,
                Source = FundingSources.Manual,
                CreatedByUserId = user!.Id,
                CreatedAt = DateTime.UtcNow
            };
            _context.FundingEntries.Add(entry);
            await _context.SaveChangesAsync();

            return Ok(entry);
        }

        [HttpPut("admin/entries/{id}")]
        [Authorize]
        public async Task<IActionResult> PutEntry(int id, [FromBody] FundingEntryDto dto)
        {
            if (!await IsAdminAsync()) return Forbid();

            var error = ValidateEntry(dto, out var note);
            if (error != null) return BadRequest(error);

            var entry = await _context.FundingEntries.FindAsync(id);
            if (entry == null) return NotFound();

            entry.ReceivedOn = dto.ReceivedOn;
            entry.AmountUsd = dto.AmountUsd;
            entry.Note = note;
            await _context.SaveChangesAsync();

            return Ok(entry);
        }

        [HttpDelete("admin/entries/{id}")]
        [Authorize]
        public async Task<IActionResult> DeleteEntry(int id)
        {
            if (!await IsAdminAsync()) return Forbid();

            var entry = await _context.FundingEntries.FindAsync(id);
            if (entry == null) return NotFound();

            if (entry.KofiPaymentId is { } paymentId)
            {
                var payment = await _context.KofiPayments.FindAsync(paymentId);
                if (payment != null)
                    payment.Status = KofiStatuses.Pending;
            }

            _context.FundingEntries.Remove(entry);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
