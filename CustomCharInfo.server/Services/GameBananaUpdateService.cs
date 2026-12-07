using System.Text.Json;
using System.Text.RegularExpressions;
using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Services
{
    public class GameBananaUpdateService
    {
        public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

        private const string ApiUrl = "https://gamebanana.com/apiv11";

        private static readonly Regex ModPagePattern = new(
            @"^https?://(?:www\.)?gamebanana\.com/mods/(\d+)(?:[/?#]|$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly HttpClient _http;
        private readonly AppDbContext _context;

        public GameBananaUpdateService(HttpClient http, AppDbContext context)
        {
            _http = http;
            _context = context;
        }

        public static long? ModIdFromUrl(string? url)
        {
            var match = ModPagePattern.Match((url ?? "").Trim());
            return match.Success && long.TryParse(match.Groups[1].Value, out var id) ? id : null;
        }

        // Newest file that is not archived, then mod's updated date, then mod's added date
        public static DateTime? LastUpdateFromMod(JsonElement mod)
        {
            long newestFile = 0;
            if (mod.TryGetProperty("_aFiles", out var files) && files.ValueKind == JsonValueKind.Array)
            {
                foreach (var file in files.EnumerateArray())
                {
                    if (file.ValueKind != JsonValueKind.Object) continue;
                    if (file.TryGetProperty("_bIsArchived", out var archived) && archived.ValueKind == JsonValueKind.True) continue;
                    newestFile = Math.Max(newestFile, Seconds(file, "_tsDateAdded"));
                }
            }

            var seconds = newestFile > 0 ? newestFile : Seconds(mod, "_tsDateUpdated");
            if (seconds <= 0) seconds = Seconds(mod, "_tsDateAdded");
            return seconds > 0 ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime : null;
        }

        private static long Seconds(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var seconds)
                ? seconds
                : 0;

        public async Task RefreshIfDueAsync(int movesetId, CancellationToken cancellationToken = default)
        {
            try
            {
                var moveset = await _context.Movesets
                    .Where(m => m.MovesetId == movesetId)
                    .Select(m => new { m.ModPageUrl, m.ReleaseStateId })
                    .FirstOrDefaultAsync(cancellationToken);
                if (moveset == null) return;
                if (moveset.ReleaseStateId != ReleaseStates.Released && moveset.ReleaseStateId != ReleaseStates.PendingUpdate) return;

                var modId = ModIdFromUrl(moveset.ModPageUrl);
                if (modId == null) return;

                var now = DateTime.UtcNow;
                var cutoff = now - CheckInterval;
                var claimed = await _context.Movesets
                    .Where(m => m.MovesetId == movesetId && (m.GameBananaCheckedAt == null || m.GameBananaCheckedAt < cutoff))
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.GameBananaCheckedAt, now), cancellationToken);
                if (claimed == 0) return;

                using var response = await _http.GetAsync(
                    $"{ApiUrl}/Mod/{modId}?_csvProperties=_tsDateAdded,_tsDateUpdated,_aFiles", cancellationToken);
                if (!response.IsSuccessStatusCode) return;

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                if (document.RootElement.ValueKind != JsonValueKind.Object) return;

                var updatedAt = LastUpdateFromMod(document.RootElement);
                if (updatedAt == null) return;

                await _context.Movesets
                    .Where(m => m.MovesetId == movesetId && (m.GameBananaUpdatedAt == null || m.GameBananaUpdatedAt < updatedAt))
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.GameBananaUpdatedAt, updatedAt), cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
            {
            }
        }
    }
}
