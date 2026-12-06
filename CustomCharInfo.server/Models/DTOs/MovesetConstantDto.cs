namespace CustomCharInfo.server.Models.DTOs
{
    public class MovesetConstantDto
    {
        public string? Value { get; set; }
        public int Kind { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
    }

    public class ConstantUseDto
    {
        public string Value { get; set; }
        public int Kind { get; set; }
        public string? Description { get; set; }
        public int MovesetId { get; set; }
        public string ModdedCharName { get; set; }
        public string SlottedId { get; set; }
    }
}
