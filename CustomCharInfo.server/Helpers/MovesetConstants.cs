using CustomCharInfo.server.Models;
using CustomCharInfo.server.Models.DTOs;

namespace CustomCharInfo.server.Helpers
{
    // Validates and normalizes the constants sent with a moveset.
    public static class MovesetConstants
    {
        private const int MaxDescriptionLength = 255;

        // Returns null and sets error when any entry is invalid.
        public static List<MovesetConstant>? Build(List<MovesetConstantDto>? dtos, out string? error)
        {
            error = null;
            var result = new List<MovesetConstant>();
            foreach (var dto in dtos ?? new())
            {
                if (!OffsetFormat.TryNormalize(dto.Value, out var value))
                {
                    error = $"Constant value '{dto.Value}' is not a hex value of up to 8 digits.";
                    return null;
                }
                if (!ConstantKinds.All.Contains(dto.Kind))
                {
                    error = $"Constant 0x{value} has an unknown kind.";
                    return null;
                }
                if (result.Any(c => c.Kind == dto.Kind && c.Value == value))
                {
                    error = $"Constant 0x{value} ({ConstantKinds.Name(dto.Kind)}) is listed more than once.";
                    return null;
                }
                var description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
                if (description?.Length > MaxDescriptionLength)
                {
                    error = $"The description of constant 0x{value} is longer than {MaxDescriptionLength} characters.";
                    return null;
                }
                result.Add(new MovesetConstant
                {
                    Value = value,
                    Kind = dto.Kind,
                    Description = description,
                    SortOrder = result.Count
                });
            }
            return result;
        }

        // One line for the edit diff.
        public static string Describe(IEnumerable<MovesetConstant> constants) =>
            string.Join(", ", constants
                .Select(c => $"0x{c.Value} ({ConstantKinds.Name(c.Kind)})" + (c.Description == null ? "" : $": {c.Description}"))
                .OrderBy(x => x));
    }
}
