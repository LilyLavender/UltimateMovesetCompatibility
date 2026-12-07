using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models
{
    public class VtableSlot
    {
        [Key]
        public int VtableSlotId { get; set; }

        public int Target { get; set; }

        public int SlotIndex { get; set; }

        [Required, MaxLength(64)]
        public string Name { get; set; }
    }
}
