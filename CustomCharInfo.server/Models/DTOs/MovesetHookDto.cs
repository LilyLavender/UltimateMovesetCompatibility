using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models.DTOs
{
    public class MovesetHookDto
    {
        [Required]
        public int HookId { get; set; }

        public string? Description { get; set; }

        public int Edition { get; set; }
        public bool SlotHookUnderDionysus { get; set; }

        public int Method { get; set; }

        public int SortOrder { get; set; }
    }
}

