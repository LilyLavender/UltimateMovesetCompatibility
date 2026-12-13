namespace CustomCharInfo.server.Models.DTOs
{
    public class MovesetMediaDto
    {
        public int? MovesetMediaId { get; set; }
        public int Kind { get; set; }
        public string? Url { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
    }

    public class MediaPickDto
    {
        public int MovesetMediaId { get; set; }
        public int Kind { get; set; }
        public string Url { get; set; }
        public string? Description { get; set; }
        public bool IsPick { get; set; }
        public int MovesetId { get; set; }
        public string SlottedId { get; set; }
        public string ModdedCharName { get; set; }
        public string? Subtitle { get; set; }

        public List<int> ModderIds { get; set; } = new();
    }

    public class SetMediaPicksDto
    {
        public List<int> MediaIds { get; set; } = new();
    }
}
