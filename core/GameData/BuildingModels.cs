using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Numbers of a kind of building that depend on the difficulty level.</summary>
    public readonly record struct BuildingModel(int Cost, int Employees = 0, int FireRisk = 0, int DamageRisk = 0);

    /// <summary>
    /// Buildings of the Pharaoh_Model_*.txt tables, by type. Each line is
    /// "type,name,{,cost,desirability x4,employees,fire risk,damage risk,...,}".
    /// </summary>
    public sealed class BuildingModels
    {
        private const int Road = 5, Clear = 9, House = 10;

        private static readonly string[] Levels = ["VeryEasy", "Easy", "Normal", "Hard", "Impossible"];

        // Normal level, for whatever the file does not have.
        private static readonly Dictionary<int, BuildingModel> Fallbacks = new()
        {
            [Road] = new(4), [Clear] = new(2), [House] = new(10, 0, 15),
        };

        private readonly Dictionary<int, BuildingModel> _models = new(Fallbacks);

        public BuildingModel this[int type] => _models.GetValueOrDefault(type);

        public int RoadCost  => this[Road].Cost;
        public int ClearCost => this[Clear].Cost;
        public int HouseCost => this[House].Cost;

        /// <summary>Table of a difficulty level, from easiest (0) to hardest (4).</summary>
        public static string FileFor(int difficulty) =>
            $"Pharaoh_Model_{Levels[Math.Clamp(difficulty, 0, Levels.Length - 1)]}.txt";

        public static BuildingModels Parse(string content)
        {
            var models = new BuildingModels();
            var found  = new HashSet<int>();
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n'))
            {
                int data = line.IndexOf('{');
                if (data < 0 || !int.TryParse(line.Split(',')[0], out int type)) continue;
                // Houses have another table after this one, with repeated numbers: the first line wins.
                if (!found.Add(type)) continue;

                int[] values = line[(data + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .TakeWhile(value => !value.Contains('}'))
                    .Select(value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : -1)
                    .ToArray();
                if (values.Length == 0 || values[0] < 0) continue;
                models._models[type] = new BuildingModel(values[0], At(5), At(6), At(7));

                int At(int index) => index < values.Length ? Math.Max(0, values[index]) : 0;
            }
            return models;
        }
    }
}
