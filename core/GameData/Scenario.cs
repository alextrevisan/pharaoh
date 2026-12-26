using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Conditions of a map or mission: date, terrain and goals. A disabled goal is null.
    /// </summary>
    public record Scenario
    {
        public const int Size = 1592;

        internal const int RankAt = 650;

        private const int GodCount      = 5;
        private const int SubtitleSize  = 64;
        private const int MonumentCount = 3;
        private const int InvasionPointCount = 16, LandingPointCount = 3;
        private const int FishingPlacesAt = 668, MostFishingPlaces = 8;
        private const int HerdPlaces = 4;

        private static readonly int[] DifficultyLimits = [100, 200, 400, 600, 900, 1300, 1700, 2100, 2500];

        /// <summary>Negative is BC.</summary>
        public int StartYear { get; private init; }
        /// <summary>Debens at the start, on normal difficulty.</summary>
        public int Funds { get; private init; }
        /// <summary>Debens that Pharaoh sends when the city first falls into debt, on normal difficulty.</summary>
        public int Help { get; private init; }
        /// <summary>The capital sends all the food that the city needs.</summary>
        public bool IsFedByCapital { get; private init; }
        public string Subtitle { get; private init; } = "";
        /// <summary>Side of the map, in cells.</summary>
        public int MapSize { get; private init; }
        /// <summary>0 humid, 1 normal, 2 arid.</summary>
        public int Climate { get; private init; }
        public int Picture { get; private init; }
        /// <summary>The rank of the player, from village elder, 0, to Pharaoh, 10.</summary>
        public int Rank { get; private init; }
        /// <summary>Years after the start when a quarter, a half and three quarters of the goals are due. Zero for none.</summary>
        public int[] Milestones { get; private init; } = [];
        /// <summary>Building only: there is no way to win or lose.</summary>
        public bool OpenPlay { get; private init; }

        public int? Culture { get; private init; }
        public int? Prosperity { get; private init; }
        public int? Monument { get; private init; }
        public int? Kingdom { get; private init; }
        public int? Population { get; private init; }
        public int? TimeLimitYears { get; private init; }
        public int? SurvivalYears { get; private init; }
        /// <summary>Houses required of level <see cref="HousingLevel"/>; 0 if not a goal.</summary>
        public int HousingCount { get; private init; }
        public int HousingLevel { get; private init; }
        public int[] Monuments { get; private init; } = [];

        /// <summary>Where people arrive at the city, in map cells.</summary>
        public (int X, int Y) Entry { get; private init; }
        /// <summary>Where caravans leave the map.</summary>
        public (int X, int Y) Exit { get; private init; }

        /// <summary>Where ships come into the map and leave it. Negative if there is no river.</summary>
        public (int X, int Y) RiverEntry { get; private init; }
        public (int X, int Y) RiverExit { get; private init; }
        public bool HasRiver => RiverEntry is { X: >= 0, Y: >= 0 };
        /// <summary>Where the fishing boats go.</summary>
        public IReadOnlyList<(int X, int Y)> FishingPlaces { get; private init; } = [];

        /// <summary>Where the herds of beasts and of game live. The climate tells what they are.</summary>
        /// <summary>Where earthquakes begin.</summary>
        public (int X, int Y)? Epicenter { get; private init; }
        public IReadOnlyList<(int X, int Y)> PredatorPlaces { get; private init; } = [];
        public IReadOnlyList<(int X, int Y)> PreyPlaces { get; private init; } = [];
        /// <summary>Each climate has two kinds of beasts: 0 hippopotamuses, crocodiles or hyenas, 1 asps, lions or scorpions.</summary>
        public int PredatorKind { get; private init; }

        /// <summary>From 0 (none) to 4 (city under attack).</summary>
        public int MilitaryActivity { get; private init; }
        /// <summary>The nation of the foreign armies.</summary>
        public int Enemy { get; private init; }
        /// <summary>Where armies arrive by land, and then by sea. Negative if there is no such point.</summary>
        public (int X, int Y)[] InvasionPoints { get; private init; } = [];
        /// <summary>Where the armies that come by the river go to.</summary>
        public IReadOnlyList<(int X, int Y)> LandingPoints { get; private init; } = [];
        /// <summary>Percentage a year on the debt of the city.</summary>
        public int InterestRate { get; private init; }
        /// <summary>From 0 (trivial) to 9 (practically impossible).</summary>
        public int Difficulty { get; private init; }

        /// <summary>Null if the chunks do not have the expected size.</summary>
        public static Scenario? Parse(byte[] scenario, byte[] events)
        {
            if (scenario.Length != Size || events.Length != ScenarioEvents.Size) return null;

            int Short(int at) => BinaryPrimitives.ReadInt16LittleEndian(scenario.AsSpan(at));
            int Int(int at) => BinaryPrimitives.ReadInt32LittleEndian(scenario.AsSpan(at));
            int? Goal(int at, bool enabled) => enabled ? Int(at) : null;

            var result = new Scenario
            {
                StartYear      = Short(0),
                Funds          = Int(32),
                Help           = Int(956),
                Subtitle       = Encoding.Latin1.GetString(scenario, 60, SubtitleSize).Split('\0')[0].Trim(),
                MapSize        = Int(44),
                IsFedByCapital = Int(740) != 0,
                Climate        = scenario[984],
                InterestRate   = scenario[1284],
                Picture        = Short(646),
                OpenPlay       = scenario[648] != 0,
                Rank           = Short(RankAt),
                Milestones     = [Int(960), Int(964), Int(968)],
                Entry          = (Short(908), Short(910)),
                Exit           = (Short(912), Short(914)),
                RiverEntry     = (Short(948), Short(950)),
                RiverExit      = (Short(952), Short(954)),
                FishingPlaces  = Enumerable.Range(0, MostFishingPlaces).Select(i => (X: Short(FishingPlacesAt + 2 * i), Y: Short(FishingPlacesAt + 2 * (MostFishingPlaces + i)))).Where(place => place.X > 0).ToArray(),
                PredatorPlaces = Enumerable.Range(0, HerdPlaces).Select(i => (X: Short(652 + i * 2), Y: Short(660 + i * 2))).Where(place => place.X > 0).ToArray(),
                PreyPlaces     = Enumerable.Range(0, HerdPlaces).Select(i => (X: Int(1000 + i * 4), Y: Int(1016 + i * 4))).Where(place => place.X > 0).ToArray(),
                Epicenter      = Short(904) >= 0 && Short(906) >= 0 ? (Short(904), Short(906)) : null,
                PredatorKind   = Short(700),
                Culture        = Goal(844, scenario[868] != 0),
                Prosperity     = Goal(848, scenario[869] != 0),
                Monument       = Goal(852, scenario[870] != 0),
                Kingdom        = Goal(856, scenario[871] != 0),
                HousingCount   = Int(860),
                HousingLevel   = Int(864),
                TimeLimitYears = Goal(884, Int(880) != 0),
                SurvivalYears  = Goal(892, Int(888) != 0),
                Population     = Goal(900, Int(896) != 0),
                Monuments      = Enumerable.Range(0, MonumentCount).Select(i => Short(1288 + i * 2)).Where(id => id != 0).ToArray(),
                Enemy          = Short(36),
                InvasionPoints = Enumerable.Range(0, InvasionPointCount).Select(i => (Short(744 + i * 2), Short(776 + i * 2))).ToArray(),
                LandingPoints  = Enumerable.Range(0, LandingPointCount).Select(i => (X: Int(1260 + i * 4), Y: Int(1272 + i * 4))).Where(place => place is { X: > 0, Y: > 0 }).ToArray(),
                MilitaryActivity = Tier(ScenarioEvents.CountInvasions(events), 0, 2, 4, 10),
            };

            // Goals count toward difficulty even when disabled.
            int gods = Enumerable.Range(0, GodCount).Select(i => Short(10 + i * 2)).Where(role => role is 1 or 2).Sum();
            int score = Int(856) + 2 * (Int(844) + Int(848) + 10 * Int(852))
                + Points(Tier(result.Population ?? 0, 500, 2000, 4000, 8000), 0, 20, 50, 80, 100)
                + Points(result.MilitaryActivity, 0, 40, 60, 80, 100)
                + Points(Tier(ScenarioEvents.CountRequests(events), 5, 10, 20, 30), 20, 40, 60, 80, 100)
                + Points(Tier(gods, 0, 2, 5, 8), 0, 20, 50, 80, 100);
            return result with { Difficulty = Tier(score, DifficultyLimits) };
        }

        /// <summary>How many of the limits the value exceeds.</summary>
        private static int Tier(int value, params int[] limits) => limits.Count(limit => value > limit);

        private static int Points(int tier, params int[] points) => points[tier];
    }
}
