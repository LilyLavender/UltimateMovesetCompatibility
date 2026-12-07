using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models.DTOs
{
    public class CreateHookDto
    {
        [MaxLength(12)]
        public string? Offset { get; set; }

        public int? GameVersionId { get; set; }

        public HookVtableInputDto? Vtable { get; set; }

        [Required]
        public string Description { get; set; }

        [Required]
        public int HookableStatusId { get; set; }

        public string? Notes { get; set; }
    }
}
