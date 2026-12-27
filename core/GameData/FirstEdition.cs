using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The texts of the game before its expansion, which many languages never went beyond. The expansion put lines in the middle of
    /// some sections, so the same number is not always the same text.
    /// </summary>
    public static class FirstEdition
    {
        private const int OfExpansion = 300; // the sections from this one on

        // How many lines the section had, and which ones of now were not there. Those after the last one are not here.
        private static readonly Dictionary<int, (int Lines, int[] New)> Grown = new()
        {
            [14]  = (50, [16]),
            [23]  = (82, [.. Range(31, 35), .. Range(85, 89)]),
            [37]  = (30, [.. Range(8, 11), .. Range(22, 25), .. Range(36, 39)]),
            [53]  = (68, [13]),
            [66]  = (167, [156]),
            [70]  = (61, [36]),
            [147] = (40, [.. Range(38, 52)]),
            [178] = (90, [26, 29, .. Range(81, 88), 95, 96]),
            [243] = (11, [3]),
        };

        // Lines that went somewhere else, or -1 if what they say is no longer there.
        private static readonly Dictionary<(int Section, int Line), int> Moved = new()
        {
            [(2, 4)] = -1, [(2, 5)] = -1, // whether the city cleans itself up
            [(3, 7)] = -1, [(3, 8)] = -1, [(3, 9)] = 7, [(3, 10)] = 8,
            [(243, 9)] = 11, [(243, 10)] = 10, [(248, 0)] = -1,
            [(67, 45)] = -1, [(67, 46)] = -1,
            [(294, 20)] = 36, [(294, 21)] = 37, [(294, 22)] = 38, [(294, 23)] = 39, [(294, 24)] = 40,
            [(297, 38)] = -1, [(297, 39)] = -1,
        };

        public static bool Is(IReadOnlyDictionary<int, string[]> sections) => sections.Count > 0 && sections.Keys.Max() < OfExpansion;

        /// <summary>The line of the section that says now what this one said, or -1.</summary>
        public static int LineNow(int section, int line, int lines)
        {
            if (Moved.TryGetValue((section, line), out int place)) return place;
            if (!Grown.TryGetValue(section, out var grown) || grown.Lines != lines) return line;
            foreach (int added in grown.New)
                if (added <= line) line++;
            return line;
        }

        private static IEnumerable<int> Range(int first, int last) => Enumerable.Range(first, last - first + 1);
    }
}
