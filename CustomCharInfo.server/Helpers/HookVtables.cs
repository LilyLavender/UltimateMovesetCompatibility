using CustomCharInfo.server.Data;
using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace CustomCharInfo.server.Helpers
{
    public static class HookVtables
    {
        // Writes submitted identity onto hook after checking it against lookup tables
        public static async Task<string?> ApplyAsync(AppDbContext context, Hook hook, HookVtableInputDto dto)
        {
            var slot = dto.VtableSlotId == null ? null : await context.VtableSlots.FindAsync(dto.VtableSlotId.Value);
            if (slot == null)
                return "Unknown vtable slot.";

            if (slot.Target == VtableTargets.Fighter)
            {
                if (string.IsNullOrWhiteSpace(dto.VanillaCharInternalName)
                    || !await context.VanillaChars.AnyAsync(c => c.VanillaCharInternalName == dto.VanillaCharInternalName))
                    return "A fighter vtable slot needs a known fighter kind.";

                hook.VanillaCharInternalName = dto.VanillaCharInternalName;
                hook.ArticleId = null;
            }
            else
            {
                if (dto.ArticleId == null || !await context.Articles.AnyAsync(a => a.ArticleId == dto.ArticleId))
                    return "A weapon vtable slot needs a known article.";

                hook.ArticleId = dto.ArticleId;
                hook.VanillaCharInternalName = null;
            }

            hook.VtableSlotId = slot.VtableSlotId;
            return null;
        }

        public static void Clear(Hook hook)
        {
            hook.VtableSlotId = null;
            hook.VanillaCharInternalName = null;
            hook.ArticleId = null;
        }

        // "mario OnFrame5" or "mario_fireball OnSearch" for action log diffs
        public static async Task<string?> LabelAsync(AppDbContext context, Hook hook)
        {
            if (hook.VtableSlotId == null)
                return null;

            var slotName = await context.VtableSlots
                .Where(s => s.VtableSlotId == hook.VtableSlotId)
                .Select(s => s.Name)
                .FirstOrDefaultAsync();
            var kind = hook.ArticleId == null
                ? hook.VanillaCharInternalName
                : await context.Articles
                    .Where(a => a.ArticleId == hook.ArticleId)
                    .Select(a => a.VanillaCharInternalName + "_" + a.ArticleName)
                    .FirstOrDefaultAsync();
            return $"{kind} {slotName}";
        }

        public static async Task<string?> ValidateMethodsAsync(AppDbContext context, List<MovesetHookDto>? hooks)
        {
            hooks ??= new();
            if (hooks.Any(h => !HookMethods.All.Contains(h.Method)))
                return "A hook's Method must be 0 (offset patch), 1 (Smashline, whole fighter), or 2 (Smashline, per costume).";

            var ids = hooks.Select(h => h.HookId).ToList();
            var rows = await context.Hooks
                .Where(h => ids.Contains(h.HookId))
                .Select(h => new { h.HookId, h.Description, HasOffset = h.Offset != null, HasVtable = h.VtableSlotId != null })
                .ToDictionaryAsync(h => h.HookId);

            foreach (var hook in hooks)
            {
                if (!rows.TryGetValue(hook.HookId, out var row)) continue;
                if (hook.Method == HookMethods.OffsetPatch && !row.HasOffset)
                    return $"\"{row.Description}\" has no offset, so it can only be used through Smashline.";
                if (HookMethods.Smashline.Contains(hook.Method) && !row.HasVtable)
                    return $"\"{row.Description}\" has no vtable slot, so it cannot be used through Smashline.";
            }

            return null;
        }

        public static string MethodSuffix(int method) =>
            method == HookMethods.OffsetPatch ? "" : $" [{HookMethods.Name(method)}]";

        public static string Describe(string? offset, string? kind, string? slotName) =>
            offset != null ? $"0x{offset}" : $"{kind} {slotName}";
    }
}
