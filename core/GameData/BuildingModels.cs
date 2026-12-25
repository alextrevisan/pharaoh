using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What a building does to the value of the land around: starts at Value next to it and, every Step cells away,
    /// goes up by Change, as far as Range.
    /// </summary>
    public readonly record struct DesirabilityModel(int Value, int Step, int Change, int Range);

    /// <summary>
    /// Numbers of a kind of building that depend on the difficulty level. The cure is how much a visit from there lowers
    /// the risk of a disease.
    /// </summary>
    public readonly record struct BuildingModel(int Cost, int Employees = 0, int FireRisk = 0, int DamageRisk = 0,
        DesirabilityModel Desirability = default, int Cure = 0);

    /// <summary>
    /// Buildings of the Pharaoh_Model_*.txt tables, by type. Each line is
    /// "type,name,{,cost,desirability x4,employees,fire risk,damage risk,...,}".
    /// </summary>
    public sealed class BuildingModels
    {
        private const int Road = 5, Clear = 9, Plot = 10;

        private static readonly string[] Levels = ["VeryEasy", "Easy", "Normal", "Hard", "Impossible"];

        // Normal level, for whatever the file does not have.
        private static readonly Dictionary<int, BuildingModel> Fallbacks = new()
        {
            [Road] = new(4), [Clear] = new(2), [Plot] = new(10, 0, 15),
        };

        private const int HouseLevels = 20, HouseColumns = 20, HouseRisks = 2;

        private readonly Dictionary<int, BuildingModel> _models = new(Fallbacks);
        private readonly HouseModel[] _houses = Enumerable.Repeat(new HouseModel(-99, 100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5, 0), HouseLevels).ToArray();

        public BuildingModel this[int type] => _models.GetValueOrDefault(type);

        public int RoadCost  => this[Road].Cost;
        public int ClearCost => this[Clear].Cost;
        public int HouseCost => this[Plot].Cost;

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
                models._models[type] = new BuildingModel(values[0], At(5), At(6), At(7),
                    new DesirabilityModel(Signed(1), At(2), Signed(3), At(4)), At(9));

                int At(int index)     => Math.Max(0, Signed(index));
                int Signed(int index) => index < values.Length ? values[index] : 0;
            }
            models.ReadHouses(content);
            return models;
        }

        private void ReadHouses(string content)
        {
            int level = 0;
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n'))
            {
                int data = line.IndexOf('{');
                if (data < 0 || !line.StartsWith("House ") || level == _houses.Length) continue;
                int[] n = line[(data + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries).Take(HouseColumns + HouseRisks)
                    .Select(value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : 0).ToArray();
                if (n.Length < HouseColumns) continue;
                _houses[level++] = new HouseModel(n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8], n[9], n[10], n[11], n[12], n[13],
                    n[14], n[17], n[18], n[19], n.ElementAtOrDefault(20), n.ElementAtOrDefault(21), n[15], n[16]);
            }
        }

        /// <summary>Of a level from 0. Beyond the last one, that of the last.</summary>
        public HouseModel House(int level) => _houses[Math.Clamp(level, 0, _houses.Length - 1)];
    }
}
