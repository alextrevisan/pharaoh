using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A line of a section of the game texts.</summary>
    public readonly record struct GameTextLine(int Section, int Line);

    /// <summary>A line of the inset: numbers and texts, side by side.</summary>
    public sealed record ReportLine(params object[] Parts);

    /// <summary>
    /// What the information panel says about a cell. Over plain land the inset comes before the text, and has
    /// whoever stands there; for the rest it comes after.
    /// </summary>
    public sealed record Report(GameTextLine Title, GameTextLine? Text, IReadOnlyList<ReportLine> Inset, bool IsLand = false);

    /// <summary>Writes the reports, with the texts the original uses in each case.</summary>
    internal static class Reports
    {
        private const int HouseNames = 29, FirstHouseName = 0;
        private const int Names = 28, Land = 70, Working = 69, Units = 8, House = 127, Resources = 23, Vacant = 128;

        // In the section about land, each name has its description this many lines below.
        private const int Descriptions = 26;
        private const int NoPeople = 0;

        // Section of each kind of building. Those in Rounds send someone out, and the other lines tell how often.
        private static readonly Dictionary<int, int> Sections = new()
        {
            [BuildingCatalog.HuntingLodge] = 154, [BuildingCatalog.Granary] = 98, [BuildingCatalog.Bazaar] = 97,
            [BuildingCatalog.Firehouse] = 164, [BuildingCatalog.Architect] = 104, [BuildingCatalog.Well] = 109,
            [BuildingCatalog.WaterSupply] = 108, [BuildingCatalog.BurningRuin] = 111, [36] = 77, [34] = 75, [35] = 76, [32] = 73, [46] = 81, [47] = 82, [49] = 84,
            [206] = 83, [51] = 85, [53] = 87, [184] = 176, [95] = 136, [112] = 124, [BuildingCatalog.GoldMine] = GoldMines, [187] = 105, [188] = 105, [189] = 105, [60] = 92, [61] = 93, [62] = 94, [64] = 96, [31] = 72, [BuildingCatalog.WorkCamp] = 179, [194] = 117,
            [BuildingCatalog.ClayPit] = 121, [BuildingCatalog.Potter] = Potters, [BuildingCatalog.Brewery] = 122, [BuildingCatalog.PapyrusMaker] = 190, [BuildingCatalog.ReedGatherer] = 116,
            [BuildingCatalog.StorageYard] = 99, [BuildingCatalog.FigFarm] = 183,
        };
        private const int GoldMines = 162, Potters = 126, GrainFarms = 112;
        private const int ProductionIs = 2, Complete = 3, LandIs = 12, Fertile = 13, StoredMaterial = 12, EmptyYard = 22, StoredReeds = 2;
        private static readonly int[] Rounds = [BuildingCatalog.Firehouse, BuildingCatalog.Architect];

        // Below this many houses found, workers are hard to get.
        private const int PoorAccess = 40;

        public static Report About(CityScene scene, int x, int y)
        {
            int id = scene.City.BuildingAt(x, y);
            if (id == 0) return AboutLand(scene.Map.TerrainAt(x, y));
            var building = scene.City.Building(id);
            if (building.Type == BuildingCatalog.StorageSpace)
                building = scene.City.Buildings().First(b => b.Type == BuildingCatalog.StorageYard && CityScene.SquareFrom(b).Contains((x, y)));
            if (BuildingCatalog.IsFarm(building.Type)) return AboutFarm(scene, building);
            if (building.Type == BuildingCatalog.StorageYard) return AboutYard(scene, building);
            return building.IsHouse ? AboutHouse(building, scene.Models) : AboutWork(building, scene.Models[building.Type].Employees);
        }

        private static Report AboutLand(Terrain terrain)
        {
            int name = Name(terrain);
            return new Report(new GameTextLine(Land, name), new GameTextLine(Land, name + Descriptions),
                [new ReportLine(new GameTextLine(Land, NoPeople))], IsLand: true);
        }

        private static int Name(Terrain terrain)
        {
            foreach (var (kind, line) in new[]
                     {
                         (Terrain.Road, 16), (Terrain.Floodplain, 29), (Terrain.Water, 13), (Terrain.Rock, 12), (Terrain.Tree, 11),
                         (Terrain.Marsh, 31), (Terrain.Rubble, 18), (Terrain.Garden, 22),
                         (Terrain.Meadow, 35), (Terrain.Dune, 32),
                     })
                if ((terrain & kind) != 0) return line;
            return 20;
        }

        private static Report AboutHouse(Building house, BuildingModels models)
        {
            if (house.Population == 0)
                return new Report(new GameTextLine(Vacant, 0), new GameTextLine(Vacant, house.HasRoad ? 1 : 2), []);

            var lines = new List<ReportLine> { new(house.Population, new GameTextLine(House, 20)) };
            if (house.Room > 0) lines.Add(new ReportLine(new GameTextLine(House, 22), house.Room));
            lines.Add(new ReportLine(new GameTextLine(House, 23)));
            lines.Add(new ReportLine(new GameTextLine(House, 26)));
            lines.InsertRange(0, Foods(house.FoodStock));
            return new Report(new GameTextLine(HouseNames, house.Level + FirstHouseName), new GameTextLine(House, Evolution.TextFor(house, models)), lines);
        }

        private static Report AboutFarm(CityScene scene, Building farm) => new(new GameTextLine(Names, farm.Type), new GameTextLine(Sections[farm.Type], 1),
        [
            new ReportLine(new GameTextLine(GrainFarms, ProductionIs), $"{farm.Progress * 100 / Farming.Ripe}%", new GameTextLine(GrainFarms, Complete)),
            new ReportLine(new GameTextLine(GrainFarms, LandIs), $"{scene.City.FertilityAt(farm.X, farm.Y)}%", new GameTextLine(GrainFarms, Fertile)),
        ]);

        private static Report AboutYard(CityScene scene, Building yard)
        {
            var report = AboutWork(yard, scene.Models[yard.Type].Employees);
            var stocks = new Storage(scene).SpacesOf(yard).Where(s => s.Goods > 0).GroupBy(s => s.Stored).OrderBy(s => s.Key)
                .Select(s => new ReportLine(s.Sum(space => space.Goods), new GameTextLine(Resources, s.Key))).ToArray();
            if (stocks.Length == 0) stocks = [new ReportLine(new GameTextLine(Sections[yard.Type], EmptyYard))];
            return report with { Inset = [.. report.Inset, .. stocks] };
        }

        private static Report AboutWork(Building building, int needed)
        {
            var title = new GameTextLine(Names, building.Type);
            GameTextLine? text = Sections.TryGetValue(building.Type, out int section) ? new GameTextLine(section, 1) : null;
            if (needed == 0) return new Report(title, text, []);

            var lines = new List<ReportLine>
            {
                new(building.Workers, new GameTextLine(Units, building.Workers == 1 ? 12 : 13), $"({needed}", new GameTextLine(Working, 0)),
            };
            if (Trouble(building) is { } trouble) lines.Add(new ReportLine(new GameTextLine(Working, trouble)));
            int staff = building.Workers * 100 / needed;
            if (Rounds.Contains(building.Type)) lines.Add(new ReportLine(new GameTextLine(section, building.Walker != 0 ? 2 : RoundsLine(staff))));
            else if (building.Type == BuildingCatalog.WaterSupply) lines.Add(new ReportLine(new GameTextLine(section, RoundsLine(staff) - 2)));
            else if (building.Type == BuildingCatalog.GoldMine)
                lines.Add(new ReportLine(new GameTextLine(section, 2), $"{building.Progress / 2}%", new GameTextLine(section, 3)));
            else if (building.Type is BuildingCatalog.ClayPit || BuildingCatalog.MaterialOf(building.Type) != null)
            {
                lines.Add(new ReportLine(new GameTextLine(section, ProductionIs), $"{building.Progress * 100 / Industry.ProgressFor(building.Type)}%",
                    new GameTextLine(section, Complete)));
                if (building.Type != BuildingCatalog.ClayPit) lines.Add(new ReportLine(new GameTextLine(section, StoredMaterial), building.Goods));
            }
            else if (building.Type is BuildingCatalog.HuntingLodge or BuildingCatalog.ReedGatherer)
            {
                lines.Add(new ReportLine(new GameTextLine(section, staff == 0 ? 5 : RoundsLine(staff) + 2)));
                lines.Add(new ReportLine(new GameTextLine(section, building.Type == BuildingCatalog.ReedGatherer ? StoredReeds : 13), building.Goods));
            }
            else if (building.Type == BuildingCatalog.Granary)
            {
                lines.Add(new ReportLine(new GameTextLine(section, 2), Food.GranaryCapacity - building.GranarySpace));
                lines.Add(new ReportLine(new GameTextLine(section, 3), building.GranarySpace));
                lines.AddRange(Foods(building.GranaryStock));
            }
            else if (building.Type == BuildingCatalog.Bazaar)
            {
                var foods = Foods(building.BazaarStock).ToArray();
                lines.Add(new ReportLine(new GameTextLine(section, staff == 0 ? 2 : foods.Length > 0 ? 3 : 4)));
                lines.AddRange(foods);
            }
            return new Report(title, text, lines);
        }

        /// <summary>A line for each food there is.</summary>
        private static IEnumerable<ReportLine> Foods(Func<int, int> stock) =>
            from food in Enumerable.Range(1, Building.FoodKinds)
            where stock(food) > 0
            select new ReportLine(stock(food), new GameTextLine(Resources, food));

        private static int? Trouble(Building building) => building switch
        {
            { HasRoad: false }           => 25,
            { HousesFound: 0 }           => 17,
            { HousesFound: < PoorAccess } => 20,
            _                            => null,
        };

        private static int RoundsLine(int staff) => staff switch
        {
            >= 100 => 4,
            >= 75  => 5,
            >= 50  => 6,
            >= 25  => 7,
            > 0    => 8,
            _      => 9,
        };
    }
}
