using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models
{
    public class MovesetMedia
    {
        public int MovesetMediaId { get; set; }

        [Required]
        public int MovesetId { get; set; }
        public Moveset Moveset { get; set; }

        public int Kind { get; set; }

        [Required, MaxLength(500)]
        public string Url { get; set; }

        [MaxLength(200)]
        public string? Description { get; set; }

        public int SortOrder { get; set; }

        public bool IsPick { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
