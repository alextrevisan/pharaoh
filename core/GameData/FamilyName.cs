using System;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    public static class FamilyName
    {
        // The name becomes a folder in Save and takes 32 bytes, with terminator, in the high score table.
        private const int MaxLength = 31;
        private const string Forbidden = "/\\:*?\"<>|";

        public static bool IsValid(string name)
        {
            string trimmed = name.Trim();
            return trimmed.Length is > 0 and <= MaxLength
                   && !trimmed.StartsWith('.') && !trimmed.EndsWith('.')
                   && !trimmed.Any(c => char.IsControl(c) || Forbidden.Contains(c));
        }
    }
}
