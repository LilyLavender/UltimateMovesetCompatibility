namespace CustomCharInfo.server.Models.DTOs
{
    public class MovesetImagesDto
    {
        public string? ThumbhImageUrl { get; set; }
        public string? MovesetHeroImageUrl { get; set; }

        public List<MovesetMediaDto>? Gallery { get; set; }
    }
}
