using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>Who fights whom depends on these.</summary>
    public enum FigureSide { None, Civilian, Soldier, Enemy, Criminal, Fifth, Sixth, Animal }

    /// <summary>
    /// How a type of person fights. The pace is in twelfths of the usual one, and the share is how many of an army are
    /// like this one, in percent.
    /// </summary>
    public readonly record struct FigureModel(FigureSide Side, int Strength, int Attack = 0, int Armor = 0, int MissileArmor = 0,
        int MissileAttack = 0, int Range = 0, int Rate = 0, int Pace = 12, int Share = 0,
        int Run = 0, int Stamina = 0);

    /// <summary>
    /// The Figure_model_*.txt tables, by type of figure and by nation of the enemy. Each line is
    /// "type,name,{,side,strength,attack,armor,armor against missiles,missile attack,range,rate,speed,share,...,}".
    /// </summary>
    public sealed class FigureModels
    {
        private const string EnemiesTitle = "ALL ENEMIES";
        private const int RowsPerNation = 5, FirstForeign = 43, Kinds = 3, EnemyTransport = 92, EnemyWarship = 93;

        private static readonly string[] Levels = ["veryeasy", "easy", "normal", "hard", "impossible"];
        // The speeds of the table, in twelfths.
        private static readonly int[] Paces = [0, 3, 4, 6, 8, 9, 12, 15, 16, 18, 20, 21, 24, 27, 28];
        // The archers, the infantry and the chariots of a nation come in another order in its table.
        private static readonly int[] RowOfKind = [1, 0, 2];

        // Normal level, for whatever the file does not have.
        private static readonly Dictionary<int, FigureModel> Fallbacks = new()
        {
            [11] = new(FigureSide.Soldier, 80, 4, 0, 1, 5, 10, 100),
            [12] = new(FigureSide.Soldier, 120, 12, 2, 3, Pace: 9),
            [13] = new(FigureSide.Soldier, 200, 15, 5, 3, 10, 8, 120, 21),
            [23] = new(FigureSide.Criminal, 10),
            [24] = new(FigureSide.Criminal, 10),
            [43] = new(FigureSide.Enemy, 70, 5, 0, 0, 4, 10, 70, Share: 30),
            [44] = new(FigureSide.Enemy, 90, 7, Share: 70),
            [54] = new(FigureSide.Enemy, 150, 12, 5, 6, Pace: 9, Share: 60),
            [55] = new(FigureSide.Enemy, 80, 4, 3, 4, 5, 10, 100, Share: 40),
            [56] = new(FigureSide.Enemy, 200, 15, 8, 6, 10, 8, 120, 21),
            [77] = new(FigureSide.Soldier, 75),
            [78] = new(FigureSide.Soldier, 300, 100, 0, 0, 15, 8, 30, Run: 4, Stamina: 800),
            [Sentries.Sentry] = new(FigureSide.Soldier, 100, 5, 0, 4, 8, 15, 50, 9),
            [82] = new(FigureSide.Animal, 8, 10, 12, 18),
            [83] = new(FigureSide.Animal, 10, 5),
            [84] = new(FigureSide.Animal, 6, 20, 16, 19),
            [88] = new(FigureSide.Soldier, 20, 5),
            [102] = new(FigureSide.Animal, 10, 5),
            [103] = new(FigureSide.Animal, 12, 10),
            [104] = new(FigureSide.Animal, 7, 4),
            [92] = new(FigureSide.Enemy, 100),
            [93] = new(FigureSide.Enemy, 100, 100, 3, 4, 15, 8, 45),
            [99] = new(FigureSide.Enemy, 70, 12, Pace: 16, Share: 100),
            [100] = new(FigureSide.Enemy, 300, 100, 5, 5, 8, 35, 6),
            [101] = new(FigureSide.Enemy, 75, 0, 3),
        };

        private readonly Dictionary<int, FigureModel> _models = new(Fallbacks);
        private readonly Dictionary<int, FigureModel> _enemies = new();

        /// <summary>The speed with twice the number in the table.</summary>
        public static int TwiceAsFast(int pace) => Paces[Math.Clamp(2 * Array.IndexOf(Paces, pace), 0, Paces.Length - 1)];

        /// <summary>The speed of those who are tired, which is 40% of the number in the table.</summary>
        public static int Tired(int pace) => Paces[Math.Max(0, Array.IndexOf(Paces, pace)) * 40 / 100];

        public static FigureModels Default { get; } = new();

        /// <summary>Table of a difficulty level, from easiest (0) to hardest (4).</summary>
        public static string FileFor(int difficulty) => $"Figure_model_{Levels[Math.Clamp(difficulty, 0, Levels.Length - 1)]}.txt";

        public FigureModel this[int type] => _models.GetValueOrDefault(type);

        /// <summary>The soldiers of foreign armies are the same three types, with the numbers of their nation.</summary>
        public FigureModel For(int type, int nation) => RowOf(type) is { } row
            && _enemies.TryGetValue(nation * RowsPerNation + row, out var model) ? model : this[type];

        private static int? RowOf(int type) => type switch
        {
            >= FirstForeign and < FirstForeign + Kinds => RowOfKind[type - FirstForeign],
            EnemyWarship   => 3,
            EnemyTransport => 4,
            _ => null,
        };

        public static FigureModels Parse(string content)
        {
            var models = new FigureModels();
            var found  = new HashSet<int>();
            bool isEnemies = false;
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n'))
            {
                if (line.StartsWith(EnemiesTitle, StringComparison.OrdinalIgnoreCase))
                {
                    isEnemies = true;
                    found.Clear();
                }
                int data = line.IndexOf('{');
                if (data < 0 || !int.TryParse(line.Split(',')[0], out int type)) continue;
                var numbers = line[(data + 1)..].Split(['}', ','], StringSplitOptions.RemoveEmptyEntries)
                    .TakeWhile(part => int.TryParse(part, out _)).Select(int.Parse).ToArray();
                if (numbers.Length < 10 || !found.Add(type)) continue;
                (isEnemies ? models._enemies : models._models)[type] = new FigureModel((FigureSide)numbers[0], numbers[1], numbers[2], numbers[3], numbers[4],
                    numbers[5], numbers[6], numbers[7], Paces[Math.Clamp(numbers[8], 0, Paces.Length - 1)], numbers[9],
                    numbers.ElementAtOrDefault(10), numbers.ElementAtOrDefault(11));
            }
            return models;
        }
    }
}
