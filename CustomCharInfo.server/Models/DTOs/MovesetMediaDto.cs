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
}
