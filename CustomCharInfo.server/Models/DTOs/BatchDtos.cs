using System.Text.Json;

namespace CustomCharInfo.server.Models.DTOs
{
    public class MovesetBatchDto
    {
        public List<int>? Ids { get; set; }
        public List<string>? SlottedIds { get; set; }
        public List<int>? GamebananaIds { get; set; }
    }

    public class PredictRequestDto
    {
        public List<JsonElement>? Movesets { get; set; }

        public bool Dionysus { get; set; }

        public List<string> Tokens() => (Movesets ?? new())
            .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : e.GetRawText())
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .ToList();
    }
}
