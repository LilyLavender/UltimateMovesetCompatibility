using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models
{
    public class MovesetConstant
    {
        public int MovesetConstantId { get; set; }

        [Required]
        public int MovesetId { get; set; }
        public Moveset Moveset { get; set; }

        [Required, MaxLength(8)]
        public string Value { get; set; }

        public int Kind { get; set; }

        [MaxLength(255)]
        public string? Description { get; set; }

        public int SortOrder { get; set; }
    }
}
