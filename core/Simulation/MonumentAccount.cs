using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How far a monument has come and the stone that it still takes, which is told in sleds.</summary>
    /// <param name="Left">What is still to come of each material, the main one first.</param>
    internal sealed record MonumentAccount(int Number, int Percent, IReadOnlyList<(int Material, int Loads)> Left)
    {
        /// <summary>What it is made of in the end, if the foreman tells it.</summary>
        public IReadOnlyList<(int Material, int Loads)> Total { get; init; } = [];
        /// <summary>The layers that are complete from side to side.</summary>
        public int Courses { get; init; }
        /// <summary>What the layer above those still takes. Empty while nobody lays blocks.</summary>
        public IReadOnlyList<(int Material, int Loads)> Course { get; init; } = [];

        private const int Texts = 178, Quantities = 8, Load = 54, LoadsWord = 55;
        private const int FirstName = 73, Done = 100, BlocksOfSled = 4;

        /// <summary>What the foreman says after how the work goes.</summary>
        public IEnumerable<ReportLine> Lines()
        {
            const int percent = 61, noCourse = 62, oneCourse = 63, courses = 64, course = 65, remainder = 68, total = 71;
            if (Percent >= Done)
            {
                if (Tell(Total, total, total, total + 1) is { } all) yield return all;
                yield break;
            }
            yield return Fill([new GameTextLine(Texts, percent)], []);
            if (Tell(Course, course, course + 1, course + 2, new GameTextLine(Texts, Courses == 0 ? noCourse : Courses == 1 ? oneCourse : courses)) is { } next) yield return next;
            if (Tell(Left, remainder, remainder + 1, remainder + 2) is { } rest) yield return rest;
        }

        /// <summary>There is a text for the first material, one for the second and one for both.</summary>
        private ReportLine? Tell(IReadOnlyList<(int Material, int Loads)> loads, int first, int second, int both, GameTextLine? before = null)
        {
            var needed = loads.Select((each, place) => (each.Material, each.Loads, Place: place)).Where(each => each.Loads > 0).ToArray();
            if (needed.Length == 0) return null;
            int line = needed.Length > 1 ? both : needed[0].Place == 0 ? first : second;
            return Fill(before is { } text ? [text, new GameTextLine(Texts, line)] : [new GameTextLine(Texts, line)], needed);
        }

        private ReportLine Fill(object[] texts, IReadOnlyList<(int Material, int Loads, int Place)> amounts)
        {
            var values = new Dictionary<string, object[]>
            {
                ["monument_name"]             = [new GameTextLine(Texts, FirstName + NameOf(Number))],
                ["percent_complete"]          = [$"{Percent}%"],
                ["number_courses_complete"]   = [Courses],
            };
            foreach (var (material, loads, place) in amounts)
            {
                string which = place == 0 ? "main" : "secondary";
                object[] quantity = [loads * (IsInPieces(material) ? Sleds.Units : BlocksOfSled), new GameTextLine(Texts, WordOf(material))];
                object[] sleds    = [loads, new GameTextLine(Quantities, loads == 1 ? Load : LoadsWord)];
                foreach (string part in new[] { "current_course", "remainder" })
                {
                    values[$"quantity_needed_{part}_{which}"] = quantity;
                    values[$"number_loads_{part}_{which}"]    = sleds;
                }
                values[$"quantity_total_{which}"] = quantity;
            }
            return new ReportLine(texts) { Values = values };
        }

        private static bool IsInPieces(int material) => material is BuildingCatalog.Bricks or BuildingCatalog.Copper;

        private static int WordOf(int material) => material switch
        {
            BuildingCatalog.Stone     => 90,
            BuildingCatalog.Limestone => 91,
            BuildingCatalog.Granite   => 92,
            BuildingCatalog.Sandstone => 93,
            BuildingCatalog.Bricks    => 94,
            BuildingCatalog.Marble    => 95,
            _                         => 96, // copper
        };

        /// <summary>The kinds have names in the middle of a phrase, in this order.</summary>
        private static int NameOf(int number) => number switch
        {
            >= 18 and <= 20 => 0,  // mastaba
            >= 13 and <= 17 => 1,  // pyramid
            >= 8 and <= 12  => 2,  // stepped pyramid
            1 or 2          => 3,  // bent pyramid
            >= 3 and <= 7   => 4,  // brick pyramid
            22 or 23        => 5,  // obelisk
            21              => 6,  // sphinx
            24              => 7,  // sun temple
            29              => 8,  // library
            37              => 9,  // Abu Simbel
            >= 33 and <= 36 => 10 + number - 33, // tombs, from small to grand
            30              => 14, // Caesareum
            28              => 15, // lighthouse
            _               => 16, // mausoleum
        };
    }
}
