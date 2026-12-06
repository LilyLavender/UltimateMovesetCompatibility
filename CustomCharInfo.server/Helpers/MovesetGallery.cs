using System.Text.RegularExpressions;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.AspNetCore.WebUtilities;

namespace CustomCharInfo.server.Helpers
{
    // Validates, normalizes, and stores the gallery sent with a moveset.
    public static partial class MovesetGallery
    {
        public const int MaxItems = 50;
        public const long MaxUploadBytes = 5 * 1024 * 1024;
        private const int MaxUrlLength = 500;
        private const int MaxDescriptionLength = 200;

        [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
        private static partial Regex YouTubeId();

        public static string? CanonicalYouTubeUrl(string? input)
        {
            if (!Uri.TryCreate(input?.Trim(), UriKind.Absolute, out var uri))
                return null;
            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                return null;

            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith("www.")) host = host[4..];
            else if (host.StartsWith("m.")) host = host[2..];

            string? id = null;
            var path = uri.AbsolutePath;
            if (host == "youtu.be")
                id = path.Trim('/');
            else if (host == "youtube.com" && path == "/watch")
                id = QueryHelpers.ParseQuery(uri.Query).TryGetValue("v", out var v) ? v.ToString() : null;
            else if (host == "youtube.com" && path.StartsWith("/shorts/"))
                id = path["/shorts/".Length..].Trim('/');

            return id != null && YouTubeId().IsMatch(id) ? $"https://www.youtube.com/watch?v={id}" : null;
        }

        // Returns null and sets error when any entry is invalid
        public static List<MovesetMedia>? Build(List<MovesetMediaDto>? dtos, out string? error)
        {
            error = null;
            dtos ??= new();
            if (dtos.Count > MaxItems)
            {
                error = $"A gallery holds at most {MaxItems} items.";
                return null;
            }

            var result = new List<MovesetMedia>();
            foreach (var dto in dtos)
            {
                string? url;
                if (dto.Kind == MediaKinds.Video)
                {
                    url = CanonicalYouTubeUrl(dto.Url);
                    if (url == null)
                    {
                        error = "Gallery videos must be YouTube links.";
                        return null;
                    }
                }
                else if (dto.Kind == MediaKinds.Image)
                {
                    url = dto.Url?.Trim();
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || url!.Length > MaxUrlLength)
                    {
                        error = $"Gallery images must be https links of up to {MaxUrlLength} characters.";
                        return null;
                    }
                }
                else
                {
                    error = "A gallery item has an unknown kind.";
                    return null;
                }

                if (result.Any(m => m.Url == url))
                {
                    error = "The gallery lists the same image or video more than once.";
                    return null;
                }
                var description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
                if (description?.Length > MaxDescriptionLength)
                {
                    error = $"A gallery description is longer than {MaxDescriptionLength} characters.";
                    return null;
                }
                result.Add(new MovesetMedia
                {
                    Kind = dto.Kind,
                    Url = url,
                    Description = description,
                    SortOrder = result.Count
                });
            }
            return result;
        }

        // Makes stored gallery match incoming one
        // Items are matched by address
        public static void Sync(Moveset moveset, List<MovesetMedia> incoming, DateTime now)
        {
            var stored = moveset.MovesetMedia.ToDictionary(m => m.Url);
            foreach (var item in incoming)
            {
                if (stored.Remove(item.Url, out var existing))
                {
                    existing.Kind = item.Kind;
                    existing.Description = item.Description;
                    existing.SortOrder = item.SortOrder;
                }
                else
                {
                    item.CreatedAt = now;
                    moveset.MovesetMedia.Add(item);
                }
            }
            foreach (var removed in stored.Values)
                moveset.MovesetMedia.Remove(removed);
        }

        public static string Describe(IEnumerable<MovesetMedia> media)
        {
            var list = media.OrderBy(m => m.SortOrder).ToList();
            return list.Count == 1 ? "1 item" : $"{list.Count} items";
        }

        public static bool SameContent(IEnumerable<MovesetMedia> a, IEnumerable<MovesetMedia> b) =>
            a.OrderBy(m => m.SortOrder).Select(m => (m.Kind, m.Url, m.Description))
                .SequenceEqual(b.OrderBy(m => m.SortOrder).Select(m => (m.Kind, m.Url, m.Description)));
    }
}
