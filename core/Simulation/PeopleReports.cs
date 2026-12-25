using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What people and animals tell about themselves in the information panel.</summary>
    internal static class PeopleReports
    {
        private const int Most = 7, Types = 64, Buildings = 28, Resources = 23, Trade = 129, UnitsOf = 20, CityNames = 195;
        private const int FirstAnimal = 68, LastAnimal = 70;
        private static readonly int[] Beasts = [82, 83, 84, 102, 103, 104, 106];
        private const int Priest = 27;

        // Sections of names, with how many there are in each.
        private static readonly (int Section, int Count) People = (254, 128), Women = (259, 32), Entertainers = (264, 32), Healers = (272, 32), Boys = (260, 16);
        private const int FirstGodNames = 266, GodNames = 16;

        // Sections of what each type says about the city.
        private const int FirstGodPhrases = 230, FishermenPhrases = 211;
        private static readonly Dictionary<int, int> Phrases = new()
        {
            [1] = 202, [2] = 203, [3] = 204, [4] = 222, [5] = 213, [7] = 245, [8] = 243, [9] = 223, [10] = 242, [15] = 226, [16] = 227, [17] = 228, [18] = 229,
            [19] = 225, [21] = 225, [Fishing.Boat] = FishermenPhrases, [26] = 219, [29] = 235, [30] = 236, [31] = 238, [32] = 239, [33] = 241, [34] = 240, [39] = 219, [Food.Boy] = 221, [73] = 209, [87] = 237, [88] = 244, [90] = 215,
        };
        // Those that only talk about what they do, and not about the city.
        private static readonly int[] WithOwnPhrases = [1, 2, 3, 4, 9, 19, 21, Fishing.Boat, Food.Boy, 73, 90];

        /// <summary>Whoever is in the cell or next to it, the nearest first.</summary>
        public static IReadOnlyList<PersonReport> Around(CityScene scene, int x, int y) =>
            (from dy in Enumerable.Range(-1, 3)
             from dx in Enumerable.Range(-1, 3)
             where scene.Map.Contains(x + dx, y + dy)
             orderby dx * dx + dy * dy
             from figure in scene.City.FiguresAt(x + dx, y + dy)
             where !figure.IsHidden && figure.Image > 0
             select About(scene, figure)).Take(Most).ToArray();

        private static PersonReport About(CityScene scene, Figure figure)
        {
            var report = new PersonReport(figure.Type, figure.Fine.X / (float)Figure.CellLength, figure.Fine.Y / (float)Figure.CellLength);
            var type   = new GameTextLine(Types, figure.Type);
            if (figure.Type is >= FirstAnimal and <= LastAnimal || Beasts.Contains(figure.Type)) return report with { Lines = [new ReportLine(type)] };
            if (figure.Type is Caravans.Leader or Caravans.Donkey or Ships.Ship) return AboutTrader(scene, figure, report, type);

            var lines = new List<ReportLine>();
            if (figure.Type is Carts.Man or Industry.YardMan)
            {
                lines.Add(figure.Building > 0 ? new ReportLine(new GameTextLine(Buildings, scene.City.Building(figure.Building).Type), type) : new ReportLine(type));
                if (figure is { Resource: > 0, Amount: > 0 })
                    lines.Add(new ReportLine(figure.Amount, new GameTextLine(Trade, UnitsOf), new GameTextLine(Resources, figure.Resource)) { Resource = figure.Resource });
            }
            else lines.Add(new ReportLine(type));
            return report with { Name = NameOf(scene, figure), Lines = lines, Phrase = PhraseOf(scene, figure) };
        }

        private static PersonReport AboutTrader(CityScene scene, Figure figure, PersonReport report, GameTextLine type)
        {
            var leader = figure;
            for (int i = 0; i < 4 && leader.Type == Caravans.Donkey && leader.Follows > 0; i++) leader = scene.City.Figure(leader.Follows);
            var city = scene.City.Commerce.Cities.Where(c => c.Number == leader.TradeCity).Select(c => (TradeCity?)c).FirstOrDefault();
            var (bought, sold) = scene.City.TraderLoads(leader.Trader);
            const int hasBought = 4, hasSold = 5;
            return report with
            {
                Lines = [city is { } home ? new ReportLine(type, new GameTextLine(CityNames, home.Name)) : new ReportLine(type),
                         new ReportLine(new GameTextLine(Trade, leader.Type == Ships.Ship ? DoingOf(leader) : leader.Action switch { Caravans.Trading => 10, Caravans.Leaving => 11, _ => 12 })),
                         new ReportLine(new GameTextLine(Trade, hasBought), bought * Commerce.Load), new ReportLine(new GameTextLine(Trade, hasSold), sold * Commerce.Load)],
            };
        }

        private static int DoingOf(Figure ship)
        {
            const int isWaiting = 6, isTrading = 7, isReturning = 8, isComing = 9;
            return ship.Action switch
            {
                Ships.Moored  => isTrading,
                Ships.Leaving => isReturning,
                Ships.GoingToQueue or Ships.InQueue => isWaiting,
                _             => isComing,
            };
        }

        private static int? GodOf(CityScene scene, Figure figure) =>
            figure is { Type: Priest, Building: > 0 } ? BuildingCatalog.GodOf(scene.City.Building(figure.Building).Type) : null;

        // Each person keeps the same name for as long as they are in the city.
        private static GameTextLine NameOf(CityScene scene, Figure figure)
        {
            if (GodOf(scene, figure) is { } god) return new GameTextLine(FirstGodNames + god, figure.Id % GodNames);
            var (section, count) = figure.Type switch
            {
                Food.Trader or Food.Buyer => Women,
                Food.Boy                  => Boys,
                >= 15 and <= 18           => Entertainers,
                >= 31 and <= 34           => Healers,
                _                         => People,
            };
            return new GameTextLine(section, figure.Id % count);
        }

        private static GameTextLine? PhraseOf(CityScene scene, Figure figure)
        {
            int section = GodOf(scene, figure) is { } god ? FirstGodPhrases + god : Phrases.GetValueOrDefault(figure.Type);
            if (section == 0) return null;
            if (!WithOwnPhrases.Contains(figure.Type)) return new GameTextLine(section, Mood(scene.City));
            const int farAway = 25;
            var (at, from) = (figure.At, figure.Source);
            return figure.Type switch
            {
                Carts.Man or Industry.YardMan => figure.Amount == 0 ? null
                    : System.Math.Max(System.Math.Abs(at.X - from.X), System.Math.Abs(at.Y - from.Y)) >= farAway ? new GameTextLine(section, 2)
                    : figure.Target == 0 ? new GameTextLine(section, 1) : null,
                Figure.Immigrant => new GameTextLine(section, figure.Id % 3),
                Fishing.Boat     => new GameTextLine(section, figure.Action switch { Fishing.Returning => 1, Fishing.Moored => 2, _ => 0 }),
                _                => new GameTextLine(section, figure.Id % 2),
            };
        }

        // The order of the phrases in each section: what is worst in the city, or how good it is.
        private static int Mood(SavedCity city)
        {
            const int hunger = 1, vacancies = 3, noJobs = 6, noShows = 7, fair = 8, good = 9;
            const int manyIdle = 15, manyVacancies = 10, goodCulture = 30, townSize = 1000;
            var houses = city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int people = houses.Sum(b => b.Population), hungry = houses.Where(b => b.Foods == 0).Sum(b => b.Population);
            if (people > 0 && hungry * 2 > people) return hunger;
            if (city.Unemployment >= manyIdle) return noJobs;
            if (city.Workforce > 0 && city.WorkersNeeded * 100 / city.Workforce >= manyVacancies) return vacancies;
            if (people >= townSize && houses.Average(b => b.Entertainment) < 10) return noShows;
            return city.Culture >= goodCulture ? good : fair;
        }
    }
}
