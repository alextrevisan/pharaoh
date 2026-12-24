using System;
using System.Globalization;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Price per cell of each building, read from the Pharaoh_Model_*.txt tables. Each line is
    /// "number,name,{,price,...,}". Whatever is missing keeps the price of the normal level.
    /// </summary>
    public record BuildingCosts(int Clear = 2, int Road = 4, int House = 10)
    {
        private const int RoadLine  = 5;
        private const int ClearLine = 9;
        private const int HouseLine = 10;

        private static readonly string[] Levels = ["VeryEasy", "Easy", "Normal", "Hard", "Impossible"];

        /// <summary>Table of a difficulty level, from easiest (0) to hardest (4).</summary>
        public static string FileFor(int difficulty) =>
            $"Pharaoh_Model_{Levels[Math.Clamp(difficulty, 0, Levels.Length - 1)]}.txt";

        public static BuildingCosts Parse(string content)
        {
            var lines  = content.ReplaceLineEndings("\n").Split('\n');
            var normal = new BuildingCosts();
            return new BuildingCosts(Find(ClearLine, normal.Clear), Find(RoadLine, normal.Road), Find(HouseLine, normal.House));

            // Houses have another table after this one, with repeated numbers: the first line wins.
            int Find(int number, int fallback)
            {
                string? line = lines.FirstOrDefault(l => l.StartsWith($"{number},", StringComparison.Ordinal) && l.Contains('{'));
                string? cost = line?[(line.IndexOf('{') + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                return int.TryParse(cost, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value >= 0 ? value : fallback;
            }
        }
    }
}
