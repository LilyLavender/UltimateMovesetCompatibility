using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;

namespace CustomCharInfo.server.Helpers
{
    // Dionysus release fields of a submitted moveset.
    public static class MovesetDionysus
    {
        public const int DefaultSlotCount = 8;
        public const int MaxSlotCount = 256;

        // Checks the mode, costume count, and row editions, then rewrites the DTO to what gets stored.
        // Returns an error message or null when the DTO is valid.
        public static string? Normalize(CreateMovesetDto dto)
        {
            var mode = dto.DionysusMode ?? DionysusModes.NonDionysusOnly;
            if (!DionysusModes.All.Contains(mode))
                return "DionysusMode must be 1 (without Dionysus only), 2 (with Dionysus only), or 3 (both).";
            dto.DionysusMode = mode;

            if (mode == DionysusModes.NonDionysusOnly)
            {
                dto.DionysusSlotCount = null;
            }
            else
            {
                var count = dto.DionysusSlotCount ?? DefaultSlotCount;
                if (count < 1 || count > MaxSlotCount)
                    return $"DionysusSlotCount must be between 1 and {MaxSlotCount}.";
                dto.DionysusSlotCount = count;
            }

            // A Dionysus-only moveset is on its own fighter and takes no slots of the base character.
            if (mode == DionysusModes.DionysusOnly)
            {
                dto.SlotsStart = null;
                dto.SlotsEnd = null;
                dto.IsSlottable = true;
            }

            foreach (var hook in dto.Hooks ?? new())
            {
                if (!Editions.All.Contains(hook.Edition))
                    return "A hook's Edition must be 0 (both), 1 (non-Dionysus only), or 2 (Dionysus only).";
                if (mode != DionysusModes.Both) hook.Edition = Editions.Both;
                if (mode == DionysusModes.NonDionysusOnly || hook.Edition == Editions.NonDionysusOnly)
                    hook.SlotHookUnderDionysus = false;
            }

            foreach (var article in dto.Articles ?? new())
            {
                if (!Editions.All.Contains(article.Edition))
                    return "An article's Edition must be 0 (both), 1 (non-Dionysus only), or 2 (Dionysus only).";
                if (mode != DionysusModes.Both) article.Edition = Editions.Both;
            }

            return null;
        }

        public static string DiffSuffix(int edition, bool slotHook = false)
        {
            var suffix = edition == Editions.Both ? "" : $" [{Editions.Name(edition)}]";
            return slotHook ? suffix + " [slot hook under Dionysus]" : suffix;
        }
    }
}
