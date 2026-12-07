namespace CustomCharInfo.server.Models.DTOs
{
    public class HookDto
    {
        public int HookId { get; set; }

        // The offset at the newest game version. Offsets holds every version with newest first.
        public string? Offset { get; set; }
        public string? GameVersion { get; set; }
        public int? OffsetStateId { get; set; }
        public List<HookOffsetDto> Offsets { get; set; }

        // Null for a hook that has only an offset.
        public HookVtableDto? Vtable { get; set; }

        public string Description { get; set; }
        public int HookableStatusId { get; set; }
        public string HookableStatus { get; set; }

        // How many movesets the requester may see use this hook.
        public int UsedByCount { get; set; }

        // Those movesets, filled in by GET {id} only.
        public List<HookUsedByDto>? UsedBy { get; set; }
    }

    public class HookVtableDto
    {
        public int VtableSlotId { get; set; }
        public int Target { get; set; }
        public int SlotIndex { get; set; }
        public string SlotName { get; set; }
        public string? VanillaCharInternalName { get; set; }
        public int? ArticleId { get; set; }
        public string Kind { get; set; }
    }

    public class HookVtableInputDto
    {
        public int? VtableSlotId { get; set; }
        public string? VanillaCharInternalName { get; set; }
        public int? ArticleId { get; set; }
    }

    public class VtableSlotDto
    {
        public int VtableSlotId { get; set; }
        public int Target { get; set; }
        public int SlotIndex { get; set; }
        public string Name { get; set; }
    }

    public class RenameVtableSlotDto
    {
        public string? Name { get; set; }
    }

    public class HookUsedByDto
    {
        public int MovesetId { get; set; }
        public string ModdedCharName { get; set; }
        public string SlottedId { get; set; }
    }
}
