using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Filters;
using CustomCharInfo.server.Helpers;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Controllers
{
    [ApiController]
    [Route("api/kofi")]
    public class KofiController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly UserManager<ApplicationUser> _userManager;

        private readonly IConfiguration _config;

        public KofiController(AppDbContext context, UserManager<ApplicationUser> userManager, IConfiguration config)
        {
            _context = context;
            _userManager = userManager;
            _config = config;
        }

        private bool TokenMatches(string? given)
        {
            var expected = _config["Kofi:VerificationToken"];
            if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(given))
                return false;
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(given),
                Encoding.UTF8.GetBytes(expected));
        }

        private static string? Text(JsonElement json, string name, int maxLength)
        {
            if (!json.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
                return null;
            var text = value.GetString()?.Trim();
            if (string.IsNullOrEmpty(text))
                return null;
            return text.Length > maxLength ? text[..maxLength] : text;
        }

        private static bool Flag(JsonElement json, string name) =>
            json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

        // Ko-fi sends the amount as text (eg "3.00")
        private static decimal? Amount(JsonElement json)
        {
            if (!json.TryGetProperty("amount", out var value))
                return null;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
                return number;
            if (value.ValueKind == JsonValueKind.String
                && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
                return parsed;
            return null;
        }

        [HttpPost("webhook")]
        [AllowAnonymous]
        [EnableRateLimiting("public")]
        [SkipPublicCacheEviction]
        [ApiExplorerSettings(IgnoreApi = true)]
        public async Task<IActionResult> Webhook([FromForm] string? data)
        {
            if (string.IsNullOrWhiteSpace(data))
                return BadRequest();

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(data);
            }
            catch (JsonException)
            {
                return BadRequest();
            }

            using (document)
            {
                var json = document.RootElement;
                if (json.ValueKind != JsonValueKind.Object)
                    return BadRequest();
                if (!TokenMatches(Text(json, "verification_token", 200)))
                    return Unauthorized();

                var messageId = Text(json, "message_id", 64);
                var amount = Amount(json);
                if (messageId == null || amount == null)
                    return BadRequest();

                if (await _context.KofiPayments.AnyAsync(p => p.MessageId == messageId))
                    return Ok();

                var now = DateTime.UtcNow;
                var timestamp = DateTime.TryParse(
                    Text(json, "timestamp", 64),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var sent) ? sent : now;

                _context.KofiPayments.Add(new KofiPayment
                {
                    MessageId = messageId,
                    KofiTransactionId = Text(json, "kofi_transaction_id", 64),
                    Timestamp = timestamp,
                    Type = Text(json, "type", 32) ?? "",
                    FromName = Text(json, "from_name", 255),
                    Message = Text(json, "message", 2000),
                    Amount = decimal.Round(amount.Value, 2),
                    Currency = Text(json, "currency", 8) ?? "",
                    IsSubscription = Flag(json, "is_subscription_payment"),
                    IsPublic = Flag(json, "is_public"),
                    Status = KofiStatuses.Pending,
                    ReceivedAt = now
                });

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // Duplicate msg
                }
                return Ok();
            }
        }

        [HttpGet("admin/payments")]
        [Authorize]
        public async Task<IActionResult> GetPayments([FromQuery] int? status = null)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin()) return Forbid();

            return Ok(await _context.KofiPayments
                .AsNoTracking()
                .Where(p => status == null || p.Status == status)
                .OrderByDescending(p => p.Timestamp)
                .ThenByDescending(p => p.KofiPaymentId)
                .ToListAsync());
        }

        // Adds the payment to the funding entries.
        [HttpPost("admin/payments/{id}/count")]
        [Authorize]
        public async Task<IActionResult> CountPayment(int id, [FromBody] KofiCountDto dto)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin()) return Forbid();

            var payment = await _context.KofiPayments.FindAsync(id);
            if (payment == null) return NotFound();
            if (payment.Status != KofiStatuses.Pending)
                return Conflict("This payment has already been handled.");

            var isUsd = string.Equals(payment.Currency, "USD", StringComparison.OrdinalIgnoreCase);
            var amountUsd = dto.AmountUsd ?? (isUsd ? payment.Amount : (decimal?)null);
            if (amountUsd == null)
                return BadRequest($"This payment is in {payment.Currency}. Give its amount in USD.");
            if (amountUsd <= 0 || decimal.Round(amountUsd.Value, 2) != amountUsd)
                return BadRequest("The amount must be above zero, in whole cents.");

            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (note?.Length > 255)
                return BadRequest("The note is longer than 255 characters.");

            _context.FundingEntries.Add(new FundingEntry
            {
                ReceivedOn = DateOnly.FromDateTime(payment.Timestamp),
                AmountUsd = amountUsd.Value,
                Note = note,
                Source = FundingSources.Kofi,
                KofiPaymentId = payment.KofiPaymentId,
                CreatedByUserId = user!.Id,
                CreatedAt = DateTime.UtcNow
            });
            payment.Status = KofiStatuses.Counted;
            await _context.SaveChangesAsync();

            return Ok(payment);
        }

        [HttpPost("admin/payments/{id}/dismiss")]
        [Authorize]
        public async Task<IActionResult> DismissPayment(int id)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin()) return Forbid();

            var payment = await _context.KofiPayments.FindAsync(id);
            if (payment == null) return NotFound();
            if (payment.Status != KofiStatuses.Pending)
                return Conflict("This payment has already been handled.");

            payment.Status = KofiStatuses.Dismissed;
            await _context.SaveChangesAsync();

            return Ok(payment);
        }

        [HttpPost("admin/payments/{id}/reopen")]
        [Authorize]
        public async Task<IActionResult> ReopenPayment(int id)
        {
            var user = await _userManager.GetRequesterAsync(_context, User);
            if (!user.IsAdmin()) return Forbid();

            var payment = await _context.KofiPayments.FindAsync(id);
            if (payment == null) return NotFound();

            var entries = await _context.FundingEntries.Where(e => e.KofiPaymentId == id).ToListAsync();
            _context.FundingEntries.RemoveRange(entries);
            payment.Status = KofiStatuses.Pending;
            await _context.SaveChangesAsync();

            return Ok(payment);
        }
    }
}
