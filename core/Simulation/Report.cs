using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A line of a section of the game texts.</summary>
    public readonly record struct GameTextLine(int Section, int Line);

    /// <summary>Numbers and texts, side by side, after the icon of a resource if there is one.</summary>
    public sealed record ReportLine(params object[] Parts)
    {
        public int Resource { get; init; }
        /// <summary>What goes into the texts in the place of each name between brackets.</summary>
        public IReadOnlyDictionary<string, object[]> Values { get; init; } = new Dictionary<string, object[]>();
    }

    /// <summary>Someone, or an animal, near the cell. The position is in cells.</summary>
    public sealed record PersonReport(int Type, float X, float Y)
    {
        /// <summary>The god that a priest serves.</summary>
        public int? God { get; init; }
        public GameTextLine? Name { get; init; }
        /// <summary>What it is, and what it carries or trades.</summary>
        public IReadOnlyList<ReportLine> Lines { get; init; } = [];
        /// <summary>What it says, and what comes next when the player wants to know more.</summary>
        public IReadOnlyList<Saying> Sayings { get; init; } = [];
    }

    /// <summary>What the information panel says about a cell, from top to bottom: the texts, the stocks, the inset and the rest.</summary>
    public sealed record Report(GameTextLine Title, IReadOnlyList<ReportLine> Text, IReadOnlyList<ReportLine> Inset, bool IsLand = false)
    {
        /// <summary>The god of the temple, whose picture is under the inset.</summary>
        public int? God { get; init; }
        /// <summary>The resource whose icon is in the corner, or zero.</summary>
        public int Output { get; init; }
        /// <summary>Rows of resources and what there is of each.</summary>
        public IReadOnlyList<IReadOnlyList<(int Resource, int Amount)>> Stocks { get; init; } = [];
        /// <summary>The stocks are those of a bazaar, in columns right above the inset.</summary>
        public bool IsBazaar { get; init; }
        /// <summary>It tells about the festivals, and one may be held from there.</summary>
        public bool IsFestivalSquare { get; init; }
        /// <summary>The stocks come with the name of each resource.</summary>
        public bool NamesStocks { get; init; }
        /// <summary>What the building has, side by side over the texts.</summary>
        public IReadOnlyList<ReportLine> Supplies { get; init; } = [];
        /// <summary>The money of the treasury that is kept there. The tax rate is by its side, and can be changed.</summary>
        public ReportLine? Vault { get; init; }
        /// <summary>How far the works are, one line under the other.</summary>
        public IReadOnlyList<ReportLine> Progress { get; init; } = [];
        public IReadOnlyList<ReportLine> Below { get; init; } = [];
        /// <summary>Where each of the texts goes, in pixels from the top of the panel. Two in the same row are side by side. Empty if they just follow each other.</summary>
        public IReadOnlyList<int> Rows { get; init; } = [];
        /// <summary>Of the panel, in pixels, and of the texts below, from its bottom.</summary>
        public int Height { get; init; } = PanelSizes.Usual;
        /// <summary>The first line below is apart from the others, as a name.</summary>
        public bool HasNameBelow { get; init; }
        public int BelowFrom { get; init; } = 105;
        /// <summary>The texts are apart from each other, as those of a courthouse.</summary>
        public bool IsSpaced { get; init; }
        /// <summary>Who knows more about it.</summary>
        public IReadOnlyList<Overseer> Overseers { get; init; } = [];
        /// <summary>The text of the button for the special orders, if the building takes any.</summary>
        public GameTextLine? Orders { get; init; }
        /// <summary>The message that explains it, among the topics of the help.</summary>
        public int Help { get; init; } = HelpTopics.Contents;
        /// <summary>If there is someone, they take the place of the title and the inset.</summary>
        public IReadOnlyList<PersonReport> People { get; init; } = [];
    }

    /// <summary>Writes the reports, with the texts the original uses in each case.</summary>
    internal static class Reports
    {
        private const int HouseNames = 29, FirstHouseName = 0;
        private const int Names = 28, TypeNames = 41, Land = 70, Working = 69, Units = 8, House = 127, Resources = 23, Vacant = 128;

        // In the section about land, each name has its description this many lines below.
        private const int Descriptions = 26;
        private const int NoPeople = 0, RoadName = 16, BridgeName = 21;

        // Section of each kind of building. Those in Rounds send someone out, and the other lines tell how often.
        private static readonly Dictionary<int, int> Sections = new()
        {
            [BuildingCatalog.HuntingLodge] = 154, [BuildingCatalog.Granary] = 98, [BuildingCatalog.Bazaar] = 97,
            [BuildingCatalog.Firehouse] = 164, [BuildingCatalog.Architect] = 104, [BuildingCatalog.Well] = 109,
            [BuildingCatalog.WaterLift] = 107, [BuildingCatalog.WaterSupply] = 108, [BuildingCatalog.BurningRuin] = 111, [36] = 77, [34] = 75, [35] = 76, [32] = 73, [46] = 81, [47] = 82, [49] = 84,
            [206] = 83, [BuildingCatalog.ScribalSchool] = 85, [53] = 87, [BuildingCatalog.Courthouse] = 176, [BuildingCatalog.Police] = 88, [95] = 136, [112] = 124, [BuildingCatalog.GoldMine] = GoldMines, [187] = 105, [188] = 105, [189] = 105, [77] = Mansion, [78] = Mansion, [79] = Mansion, [60] = 92, [61] = 93, [62] = 94, [63] = 95, [64] = 96, [65] = 92, [66] = 93, [67] = 94, [68] = 95, [69] = 96, [BuildingCatalog.CopperMine] = 193, [BuildingCatalog.GemMine] = 163, [BuildingCatalog.GraniteQuarry] = 192, [BuildingCatalog.StoneQuarry] = 118, [BuildingCatalog.LimestoneQuarry] = 119, [BuildingCatalog.SandstoneQuarry] = 194,
            [BuildingCatalog.Weaver] = 123, [BuildingCatalog.Jeweler] = 125, [31] = 72, [BuildingCatalog.Bandstand] = 71, [BuildingCatalog.Pavilion] = 74, [BuildingCatalog.WorkCamp] = 179, [BuildingCatalog.CattleRanch] = 117,
            [BuildingCatalog.WoodCutter] = 120, [BuildingCatalog.Brickworks] = 180, [BuildingCatalog.ChariotMaker] = 185, [BuildingCatalog.Academy] = 135,
            [BuildingCatalog.Gatehouse] = 168, [BuildingCatalog.Tower] = 170,
            [BuildingCatalog.ClayPit] = 121, [BuildingCatalog.Potter] = Potters, [BuildingCatalog.Brewery] = 122, [BuildingCatalog.PapyrusMaker] = 190, [BuildingCatalog.ReedGatherer] = 116,
            [BuildingCatalog.StorageYard] = 99, [BuildingCatalog.Dock] = 101, [BuildingCatalog.FishingWharf] = 102, [BuildingCatalog.Shipwright] = 100, [BuildingCatalog.TransportWharf] = 174, [BuildingCatalog.WarshipWharf] = 175, [BuildingCatalog.Ferry] = 159, [BuildingCatalog.FigFarm] = 183, [BuildingCatalog.LettuceFarm] = 113, [BuildingCatalog.PomegranateFarm] = 114, [BuildingCatalog.FlaxFarm] = 115,
            [BuildingCatalog.BarleyFarm] = 181, [BuildingCatalog.ChickpeaFarm] = 182, [BuildingCatalog.FestivalSquare] = 188,
            [BuildingCatalog.BricklayersGuild] = Guild, [BuildingCatalog.StonemasonsGuild] = 173, [BuildingCatalog.CarpentersGuild] = 171, [BuildingCatalog.TaxCollector] = TaxOffice, [BuildingCatalog.GrainFarm] = GrainFarms,
            [BuildingCatalog.Roadblock] = 155, [BuildingCatalog.HennaFarm] = 306, [BuildingCatalog.ArtisansGuild] = 312, [BuildingCatalog.PaintMaker] = 313, [BuildingCatalog.LampMaker] = 314, [BuildingCatalog.Zoo] = 308,
        };
        private const int Mansion = 103, Guild = 172, Foreman = 178;
        private const int GoldMines = 162, Potters = 126, GrainFarms = 112, TaxOffice = 106;
        private const int ProductionIs = 2, Complete = 3, LandIs = 12, Fertile = 13, StoredMaterial = 12, EmptyYard = 22, StoredReeds = 2, StoredMeat = 13,
            FirstStaffLine = 6, NoStaff = 5, NoMaterial = 11, NoOther = 12, StoredFirst = 13, StoredOther = 14, VaultsHold = 2;
        // The button for the special orders.
        private static readonly Dictionary<int, int> OrderLines = new() { [BuildingCatalog.StorageYard] = 2, [BuildingCatalog.Granary] = 5, [BuildingCatalog.Bazaar] = 6 };
        private static readonly int[] Rounds = [BuildingCatalog.Firehouse, BuildingCatalog.Police, BuildingCatalog.Architect];
        // Schools say how many artists they train, and the health offices only whether they work.
        private static readonly int[] Schools = [BuildingCatalog.Conservatory, BuildingCatalog.DanceSchool, BuildingCatalog.JugglerSchool], Offices = [BuildingCatalog.Physician, BuildingCatalog.Apothecary, BuildingCatalog.Dentist];
        internal static readonly int[] Goods = [Building.Pottery, Building.Luxuries, Building.Linen, Building.Beer];

        // Below this many houses found, workers are hard to get.
        private const int PoorAccess = 40;

        /// <summary>The list has the resources that the city may ever have.</summary>
        public static Report About(CityScene scene, int x, int y, IReadOnlyList<int> known)
        {
            var report = Describe(scene, x, y, known);
            if (report.People.Count > 0) return report with { Help = HelpTopics.People };
            int id = scene.City.BuildingAt(x, y);
            if (id == 0) return report with { Help = HelpFor(scene, x, y) };
            var building = WholeOf(scene, scene.City.Building(id), x, y);
            return report with { Help = HelpFor(scene, x, y), Overseers = OverseersOf.For(scene, building), Height = PanelSizes.Of(building.Type) };
        }

        private static int HelpFor(CityScene scene, int x, int y)
        {
            int id = scene.City.BuildingAt(x, y);
            if (id == 0) return (scene.Map.TerrainAt(x, y) & Terrain.Road) != 0 ? HelpTopics.Roads : HelpTopics.Contents;
            var building = scene.City.Building(id);
            if (building.IsHouse) return HelpTopics.Houses;
            if (building.Type is Forts.Fort or Forts.Ground) return HelpTopics.Forts;
            return BuildingCatalog.IsOfMonument(building.Type) ? HelpTopics.OfMonument(NumberOf(scene, building)) : HelpTopics.OfBuilding(building.Type);
        }

        private static int NumberOf(CityScene scene, Building part)
        {
            var pyramids = new PyramidWorks(scene, new Walking(scene), new Sleds(scene, new Walking(scene), new Storage(scene)));
            return pyramids.PlanOf(pyramids.DoorOf(part)).Number;
        }

        /// <summary>The building that answers for one: the first stage for the whole venue, and the yard for its spaces.</summary>
        internal static Building WholeOf(CityScene scene, Building building, int x, int y) =>
            Venues.Has(building.Type) ? scene.StagesOf(building)[0]
            : TempleComplex.Has(building.Type) ? new TempleComplexes(scene).FirstOf(building)
            : building.Type == BuildingCatalog.StorageSpace
                ? scene.City.Buildings().First(b => b.Type == BuildingCatalog.StorageYard && b.Cells().Contains((x, y))) : building;

        private static Report Describe(CityScene scene, int x, int y, IReadOnlyList<int> known)
        {
            int id = scene.City.BuildingAt(x, y);
            if (id == 0) return AboutLand(scene, x, y);
            var building = WholeOf(scene, scene.City.Building(id), x, y);
            var foods = known.Where(resource => resource <= Building.FoodKinds).ToArray();
            if (BuildingCatalog.IsOfMonument(building.Type)) return AboutMonument(scene, building);
            if (Obelisk.OfType(building.Type) != null) return AboutObelisk(scene, building);
            if (building.Type == SunTemple.Type) return AboutSunTemple(scene, building);
            if (building.Type == Sphinx.Type) return AboutSphinx(scene);
            if (building.Type == BuildingCatalog.Mausoleum) return AboutMausoleum(scene, building);
            if (RoyalTomb.OfType(building.Type) != null) return AboutTomb(scene, building);
            if (building.Type == AbuSimbel.Type) return AboutAbuSimbel(scene, building);
            if (AlexandrianMonument.OfType(building.Type) != null) return AboutAlexandrian(scene, building);
            if (building.IsHouse) return AboutHouse(scene, building, foods);
            if (building.Type == BuildingCatalog.BurningRuin) return AboutRuin(scene.City, x, y, Sections[building.Type]);
            if (building.Type is Forts.Fort or Forts.Ground) return AboutFort(scene.City.Company(building.Company));
            if (Statues.Contains(building.Type)) return Decoration(80);
            int section = Sections.GetValueOrDefault(building.Type), needed = scene.Models[building.Type].Employees;
            var title = HasOwnTitle(building.Type) ? new GameTextLine(section, 0) : new GameTextLine(Names, building.Type);
            var report = needed == 0
                ? new Report(title, section > 0 ? [Line(section, 1)] : [], [])
                : new Report(title, [], [Staff(building, needed)]);
            if (building.Type == BuildingCatalog.FestivalSquare)
                return report with { Text = [Line(section, 1)], IsFestivalSquare = true };
            if (BuildingCatalog.IsMansion(building.Type)) return AboutMansion(scene.City.Family, report);
            if (building.Type is >= BuildingCatalog.FirstTemple and < BuildingCatalog.FirstComplex + BuildingCatalog.Gods or >= BuildingCatalog.FirstShrine and < BuildingCatalog.FirstShrine + BuildingCatalog.Gods)
                return AboutTemple(scene.Map, building, report);
            if (needed == 0) return report;
            report = AboutWork(scene, building, report, section, building.Workers * 100 / needed, foods);
            return building.Orders == 0 || !OrderLines.TryGetValue(building.Type, out int line) ? report : report with { Orders = new GameTextLine(section, line) };
        }

        private static ReportLine Line(int section, int line) => new(new GameTextLine(section, line));

        /// <summary>The others have the name that is in the menu.</summary>
        /// <summary>The texts have the word for one before that for any other number.</summary>
        private static GameTextLine Deben(int amount) => new(Units, Math.Abs(amount) == 1 ? 0 : 1);

        private static bool HasOwnTitle(int type) => BuildingCatalog.IsFarm(type) || type is BuildingCatalog.ChariotMaker or BuildingCatalog.Academy or BuildingCatalog.TaxCollector
            or >= BuildingCatalog.FirstTemple and < BuildingCatalog.FirstComplex + BuildingCatalog.Gods;

        /// <summary>Its god says everything. Shrines have nobody at work.</summary>
        private static Report AboutTemple(CityMap map, Building temple, Report report)
        {
            const int shrines = 161, noRoad = 25;
            bool isShrine = temple.Type >= BuildingCatalog.FirstShrine;
            bool isReached = isShrine ? Gods.IsReached(map, temple) : temple.HasRoad;
            int god = BuildingCatalog.GodOf(temple.Type)!.Value;
            return report with
            {
                Title = isShrine ? new GameTextLine(shrines, 2 * god) : report.Title, Text = [], Inset = isShrine ? [] : report.Inset,
                God   = isReached ? god : null, Below = isReached ? [] : [Line(Working, noRoad)], BelowFrom = 128,
            };
        }

        private static Report AboutMansion(Family family, Report report)
        {
            const int perMonth = 2, firstRank = 3;
            return report with
            {
                Text = [new ReportLine(new GameTextLine(Mansion, firstRank + family.SalaryRank), family.Salary, new GameTextLine(Mansion, perMonth))],
                Below = [Line(Mansion, 1)],
            };
        }

        /// <summary>The fewer workers, the longer it takes with the ship at the dock, or with the next one.</summary>
        private static Report AboutDock(CityScene scene, Building dock, Report report, int staff)
        {
            const int withShip = 2, withoutShip = 6, half = 50, all = 100;
            int section = Sections[BuildingCatalog.Dock];
            int line    = staff <= 0 ? 0 : staff < half ? 1 : staff < all ? 2 : 3;
            return report with { Text = [Line(section, (dock.Ship != 0 && Ships.IsAt(scene.City.Figure(dock.Ship)) ? withShip : withoutShip) + line)], Rows = [ServiceRow] };
        }

        /// <summary>What the boat of the wharf is doing.</summary>
        private static int FishingLine(SavedCity city, Building wharf)
        {
            const int noBoat = 2, goingOut = 3, fishing = 4, coming = 5, preparing = 6, returning = 7, noFish = 8;
            return Fishing.DoingOf(city, wharf) switch
            {
                null or Fishing.Sinking => noBoat,
                _ when city.Scenario.FishingPlaces.Count == 0 => noFish,
                Fishing.GoingToFish => goingOut,
                Fishing.AtWork      => fishing,
                Fishing.Moored      => preparing,
                Fishing.Returning   => returning,
                _                   => coming,
            };
        }

        // The order of the lines is not the same for every stage. Each number has a bit for each kind of show.
        private const int Juggling = 1, Music = 2, Dance = 4;
        private static readonly Dictionary<int, (int Closed, int[] Lines)> StageLines = new()
        {
            [BuildingCatalog.Booth]     = (4, [2, 3]),
            [BuildingCatalog.Bandstand] = (6, [2, 5, 4, 3]),
            [BuildingCatalog.Pavilion]  = (10, [2, 7, 8, 6, 9, 5, 4, 3]),
        };

        private static int ShowsLine(Building stage, int staff)
        {
            var (closed, lines) = StageLines[stage.Type];
            int shows = (stage.DaysOfJugglers > 0 ? Juggling : 0) | (stage.DaysOfMusic > 0 ? Music : 0) | (stage.DaysOfDance > 0 ? Dance : 0);
            return staff == 0 ? closed : lines[shows & lines.Length - 1];
        }

        /// <summary>For how long each show goes on. The line after the one for no show is for the days.</summary>
        private static IEnumerable<ReportLine> AboutShows(Building stage, int section) => (stage.Type switch
        {
            BuildingCatalog.Booth     => new[] { (5, stage.DaysOfJugglers) },
            BuildingCatalog.Bandstand => [(9, stage.DaysOfJugglers), (7, stage.DaysOfMusic)],
            _                         => [(11, stage.DaysOfJugglers), (13, stage.DaysOfMusic), (15, stage.DaysOfDance)],
        }).Select(show => show.Item2 == 0 ? Line(section, show.Item1) : new ReportLine(new GameTextLine(section, show.Item1 + 1), show.Item2, new GameTextLine(Units, 45)));

        private static Report AboutShipwright(CityScene scene, Building shipwright, Report report, int section)
        {
            const int production = 2, complete = 3, nothing = 4, building = 5, repairing = 6, stored = 7, shipWithoutWood = 9, repairsWithoutWood = 10;
            var shipwrights = new Shipwrights(scene, new Walking(scene), new Combat(scene, new Walking(scene), FigureModels.Default));
            bool hasWood = shipwright.Goods >= Shipwrights.WoodPerShip;
            bool repairs = Shipwrights.IsRepairing(shipwright);
            int doing    = repairs ? shipwright.Goods == 0 ? repairsWithoutWood : repairing
                : shipwright.Order != 0 ? hasWood || !Shipwrights.IsBuildingShip(shipwright) ? building : shipWithoutWood
                : shipwrights.WaitingFor(shipwright) > 0 && shipwright.Goods == 0 ? repairsWithoutWood
                : shipwrights.LacksShips && !hasWood ? shipWithoutWood
                : nothing;
            int percent = Math.Min(100, shipwright.Progress * 100 / Shipwrights.BoatProgress);
            var wood    = new ReportLine(new GameTextLine(section, stored), shipwright.Goods, new GameTextLine(Units, 11)) { Resource = BuildingCatalog.Wood };
            var said    = Line(section, doing);
            return shipwright.Order == 0 || repairs
                ? report with { Text = [wood, said], Rows = [StoredWoodRow, ShipwrightRow] }
                : report with
                {
                    Text = [wood, new(new GameTextLine(section, production), $"{percent}%", new GameTextLine(section, complete)), said],
                    Rows = [StoredWoodRow, ShipProgressRow, ShipwrightRow],
                };
        }

        private static ReportLine Staff(Building building, int needed) =>
            new(building.Workers, new GameTextLine(Units, building.Workers == 1 ? 12 : 13), $"({needed}", new GameTextLine(Working, 0));

        private static Report AboutLand(CityScene scene, int x, int y)
        {
            if (Ditches.IsSeen(scene.Map, (x, y)) && (scene.Map.TerrainAt(x, y) & Terrain.Road) == 0) return AboutDitch(scene, x, y);
            if (AboutDecoration(scene.Map, x, y) is { } decoration) return decoration;
            if (Name(scene.Map.TerrainAt(x, y)) == RubbleName) return AboutRuin(scene.City, x, y, Rubble);
            bool isPlaza = Beautification.IsPlaza(scene.Map.ImageAt(x, y));
            int name   = scene.Map.BridgeAt(x, y) != 0 ? BridgeName : Name(scene.Map.TerrainAt(x, y) & (scene.Map.IsFerryLane(x, y) ? ~Terrain.Road : ~default(Terrain)));
            var people = PeopleReports.Around(scene, x, y);
            // The road only has a description when nobody is there to look at.
            bool isRoad = name == RoadName;
            return new Report(isPlaza ? new GameTextLine(PlazaTexts, 0) : new GameTextLine(Land, name), [], [Line(Land, NoPeople)], IsLand: true)
            {
                Below  = isRoad && people.Count > 0 ? [] : [isPlaza ? Line(PlazaTexts, 1) : Line(Land, name + Descriptions)],
                BelowFrom = LandText,
                People = people,
            };
        }

        private const int PlazaTexts = 137, Rubble = 140, RubbleName = 18, LandText = 113, DecorationText = 158;

        /// <summary>Gardens and walls tell what they are for, whoever is there.</summary>
        private static Report? AboutDecoration(CityMap map, int x, int y)
        {
            const int gardens = 79, mudWall = 139, brickWall = 165, wall = 166;
            const Terrain otherWall = (Terrain)0x400000;
            var terrain = map.TerrainAt(x, y);
            if ((terrain & Terrain.Garden) != 0) return Decoration(gardens);
            if ((terrain & Terrain.Wall) == 0 || (terrain & Terrain.Building) != 0) return null;
            return Decoration((terrain & Terrain.Brick) != 0 ? brickWall : (terrain & otherWall) != 0 ? wall : mudWall);
        }

        private static Report Decoration(int section, int line = 0) =>
            new(new GameTextLine(section, line), [], []) { Below = [Line(section, line + 1)], Height = PanelSizes.Small, BelowFrom = DecorationText };

        /// <summary>What is left of a building, burning or not, and which one it was.</summary>
        private static Report AboutRuin(SavedCity city, int x, int y, int section)
        {
            const int fromBottom = 173;
            int building = city.Land.RuinAt(x, y);
            return Decoration(section) with { Below = building == 0 ? [Line(section, 1)] : [Line(TypeNames, building), Line(section, 1)], BelowFrom = building == 0 ? 143 : fromBottom, HasNameBelow = building != 0 };
        }

        private static Report AboutDitch(CityScene scene, int x, int y)
        {
            const int section = 141, hasWater = 1, isDry = 2;
            return new Report(new GameTextLine(section, 0), [], [])
            {
                Below = [Line(section, Ditches.IsFull(scene.Map.ImageAt(x, y)) ? hasWater : isDry)], Height = PanelSizes.Ditch, BelowFrom = 120,
            };
        }

        private static int Name(Terrain terrain)
        {
            foreach (var (kind, line) in new[]
                     {
                         (Terrain.Road, RoadName), (Terrain.Floodplain, 29), (Terrain.Water, 13), (Terrain.Rock, 12), (Terrain.Tree, 11),
                         (Terrain.Wall, 34), (Terrain.Marsh, 31), (Terrain.Rubble, RubbleName), (Terrain.Garden, 22),
                         (Terrain.Meadow, 35), (Terrain.Dune, 32),
                     })
                if ((terrain & kind) != 0) return line;
            return 20;
        }

        private static Report AboutHouse(CityScene scene, Building house, int[] foods)
        {
            const int occupants = 20, tooMany = 21, extraRoom = 22, untaxed = 23, generated = 24, inTax = 25, noCrime = 26;
            if (house.Population == 0) return new Report(new GameTextLine(Vacant, 0), [Line(Vacant, house.HasRoad ? 1 : 2)], []);

            var people = new List<object> { house.Population, new GameTextLine(House, occupants) };
            if (house.Room > 0) people.AddRange([new GameTextLine(House, extraRoom), house.Room]);
            else if (house.Room < 0) people.AddRange([-house.Room, new GameTextLine(House, tooMany)]);
            return new Report(new GameTextLine(HouseNames, house.Level + FirstHouseName), Evolution.Explain(scene, house),
            [
                new ReportLine([.. people]),
                house.TaxCoverage == 0 ? Line(House, untaxed) : new ReportLine(new GameTextLine(House, generated),
                    Finance.DueFrom(scene, house) * scene.City.CurrentMonth, Deben(Finance.DueFrom(scene, house) * scene.City.CurrentMonth), new GameTextLine(House, inTax)),
                Line(House, noCrime + CrimeSeenBy(house)),
            ])
            {
                Stocks = [Stock(foods, house.FoodStock), Stock(Goods, house.GoodStock)],
            };
        }

        /// <summary>The worse people feel, the more crime they tell about.</summary>
        private static int CrimeSeenBy(Building house) => house.Spirits switch { >= 50 => 0, >= 40 => 1, >= 30 => 2, >= 20 => 3, >= 10 => 4, >= 1 => 5, _ => 6 };

        private static (int, int)[] Stock(int[] resources, Func<int, int> amount) => resources.Select(resource => (resource, amount(resource))).ToArray();

        private static readonly int[] Statues = [41, 42, 43];

        /// <summary>1 if its peasants work in farms, 2 if in monuments, and 3 for both.</summary>
        private static int ErrandsOf(CityScene scene, Building camp)
        {
            int errands = 0;
            foreach (var peasant in scene.City.Figures().Where(f => f.Type == Farming.Peasant && f.Building == camp.Id))
                errands |= peasant.Action == Farming.ToFarm ? 1 : 2;
            return errands;
        }

        private static Report AboutWork(CityScene scene, Building building, Report report, int section, int staff, int[] foods)
        {
            var inset = new List<ReportLine>(report.Inset);
            if ((!BuildingCatalog.IsFarm(building.Type) || !scene.IsOnFloodplain(building)) && Trouble(building) is { } trouble) inset.Add(Line(Working, trouble));
            report = report with { Inset = inset };
            if (section == 0 && !BuildingCatalog.IsFarm(building.Type)) return report;

            int type = building.Type;
            if (BuildingCatalog.IsFarm(type)) return scene.IsOnFloodplain(building) ? AboutFarm(scene, building, report, section) : AboutMeadowFarm(scene, building, report, section, staff);
            if (type == BuildingCatalog.WaterLift) return report with { Text = [Line(section, building.Lift == LiftState.Dry ? 3 : staff == 0 ? 2 : 1)] };
            if (Rounds.Contains(type))
            {
                report = report with { Text = [.. staff == 0 ? [] : new[] { Line(section, building.Walker != 0 ? 2 : 3) }, Line(section, RoundsLine(staff))] };
                report = report with { Rows = staff == 0 ? [ServiceRow] : [ServiceRow, ServiceRow + TextHeight] };
                if (type == BuildingCatalog.Police) return report with { Text = [.. report.Text, .. Thefts(scene.City, section)], Rows = [.. report.Rows, TheftsRow, TheftsRow + 15] };
                return type == BuildingCatalog.Firehouse ? report with { Below = [Line(section, 1)], BelowFrom = 113 } : report;
            }
            if (type == BuildingCatalog.WaterSupply || Schools.Contains(type)) return report with { Text = [Line(section, RoundsLine(staff) - 2)] };
            if (type is BuildingCatalog.ScribalSchool or BuildingCatalog.Library or BuildingCatalog.Mortuary) return report with
            {
                Text = [new ReportLine(building.Goods, new GameTextLine(Resources, BuildingCatalog.MaterialOf(type)!.Value)) { Resource = BuildingCatalog.MaterialOf(type)!.Value },
                        Line(section, staff == 0 ? 2 : building.Goods > 0 ? 3 : type == BuildingCatalog.Mortuary ? 4 : 2)],
            };
            if (type == BuildingCatalog.Recruiter) return report with { Text = AboutTraining(scene, building, section, staff) };
            if (type == BuildingCatalog.Tower) return report with { Text = [Line(section, staff == 0 ? 2 : Sentries.HasGuard(scene.City, building) ? 3 : 4)], Below = [Line(section, 1)] };
            if (type == BuildingCatalog.WorkCamp) return report with { Text = [Line(section, staff == 0 ? 2 : ErrandsOf(scene, building) is > 0 and var errands ? 4 + errands : 3)], Below = [Line(section, 1)] };
            if (Offices.Contains(type)) return report with { Text = [Line(section, staff == 0 ? 2 : 3)] };
            if (type == BuildingCatalog.TaxCollector || BuildingCatalog.IsPalace(type))
            {
                var vault = new ReportLine(new GameTextLine(section, VaultsHold), building.Money, Deben(building.Money));
                return report with { Vault = vault, Text = type == BuildingCatalog.TaxCollector ? [Line(section, CollectorsLine(scene.City, staff))] : [] };
            }
            if (type == BuildingCatalog.Courthouse)
            {
                const int vaultHolds = 9, isOut = 7, isIn = 8, nobody = 2, full = 6;
                var money = new ReportLine(new GameTextLine(section, vaultHolds), building.Money, Deben(building.Money));
                return report with
                {
                    Text  = staff == 0 ? [money, Line(section, nobody)] : [money, Line(section, building.Walker != 0 ? isOut : isIn), Line(section, full + RoundsLine(100) - RoundsLine(staff))],
                    Below = [Line(section, 1)], BelowFrom = 113, IsSpaced = true,
                };
            }
            if (type == BuildingCatalog.Granary)
                return report with
                {
                    Text   = [new ReportLine(new GameTextLine(section, 2), Food.GranaryCapacity - building.GranarySpace, new GameTextLine(Units, 17)),
                              new ReportLine(new GameTextLine(section, 3), building.GranarySpace, new GameTextLine(Units, 17))],
                    Stocks = [Stock(foods, building.GranaryStock)], NamesStocks = true, Inset = [.. inset, AboutMan(scene, building)],
                };
            if (type == BuildingCatalog.Bazaar)
            {
                const int idle = 2, noFood = 4, isIn = 10, isOut = 11, isBack = 12;
                if (staff == 0) return report with { Text = [Line(section, idle)], IsBazaar = true };
                var trader  = scene.City.Figure(building.Walker);
                bool isFed  = foods.Any(food => building.BazaarStock(food) > 0);
                inset.Add(building.Walker == 0 ? Line(section, isIn) : trader.Action == FigureAction.Returning ? Line(section, isBack) with { Resource = trader.Resource } : Line(section, isOut));
                return report with
                {
                    Text     = isFed ? [] : [Line(section, noFood)],
                    Stocks   = isFed ? [Stock(foods, building.BazaarStock), Stock(Goods, building.BazaarStock)] : [Stock(Goods, building.BazaarStock)],
                    IsBazaar = true,
                };
            }
            if (type == BuildingCatalog.StorageYard) return AboutYard(scene, building, report);
            if (type == BuildingCatalog.Dock) return AboutDock(scene, building, report, staff);
            if (type == BuildingCatalog.FishingWharf) return report with { Text = [Line(section, FishingLine(scene.City, building))], Rows = [ServiceRow] };
            if (type == BuildingCatalog.Shipwright) return AboutShipwright(scene, building, report, section);
            if (type is BuildingCatalog.TransportWharf or BuildingCatalog.WarshipWharf) return building.OrderedBoat == 0
                ? report with { Text = [Line(section, 1)], Rows = [WharfRow] }
                : report with { Text = [Line(section, building.Ship != 0 ? 2 : 3), Line(section, 1)], Rows = [ShipRow, WharfRow] };
            if (type == BuildingCatalog.Ferry) return report with { Text = WorryAbout(scene, building) is { } worry ? [Line(section, worry)] : [] };
            if (Venues.Has(type)) return report with { Text = [Line(section, ShowsLine(building, staff))], Inset = [.. inset, .. AboutShows(building, section)] };
            if (type == BuildingCatalog.SenetHouse)
            {
                const int noBeer = 2, plays = 3, nobody = 4, stored = 7;
                return report with
                {
                    Text  = [Line(section, staff == 0 ? nobody : building.Goods == 0 ? noBeer : plays)],
                    Inset = [.. inset, new ReportLine(new GameTextLine(section, stored), building.Goods) { Resource = BuildingCatalog.MaterialOf(type)!.Value }],
                };
            }

            if (type == BuildingCatalog.Zoo)
            {
                const int hasAnimals = 1, noMeat = 2, noStraw = 3, nobody = 4, meat = 6, straw = 7;
                return report with
                {
                    Supplies = [Supply(meat, building.Goods, BuildingCatalog.GameMeat), Supply(straw, building.OtherGoods, BuildingCatalog.Straw)],
                    Text     = [Line(section, staff == 0 ? nobody : building.Goods == 0 ? noMeat : building.OtherGoods == 0 ? noStraw : hasAnimals)],
                };
                ReportLine Supply(int line, int amount, int resource) => new(new GameTextLine(section, line), amount, new GameTextLine(Units, amount == 1 ? 10 : 11)) { Resource = resource };
            }

            int staffLine = staff == 0 ? NoStaff : RoundsLine(staff) - RoundsLine(100) + FirstStaffLine;
            if (type == BuildingCatalog.Academy)
            {
                const int isIncomplete = 1, hasNobody = 2, teaches = 3;
                return report with { Text = [Line(section, staff == 0 ? hasNobody : staff < 100 ? isIncomplete : teaches)] };
            }
            if (type is BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild) return report with { Text = [Line(section, staffLine)], Rows = [WorkshopRow], Output = BuildingCatalog.MaterialOf(type) ?? 0 };
            if (type == BuildingCatalog.ArtisansGuild)
            {
                const int nobody = 2, full = 3, noPaint = 8, noClay = 9, paint = 10, clay = 11;
                int line = staff == 0 ? nobody : building.Goods == 0 ? noPaint : building.OtherGoods == 0 ? noClay : RoundsLine(staff) - RoundsLine(100) + full;
                return report with
                {
                    Text =
                    [
                        new ReportLine(new GameTextLine(section, paint), building.Goods, new GameTextLine(Units, 11)) { Resource = BuildingCatalog.Paint },
                        new ReportLine(new GameTextLine(section, clay), building.OtherGoods, new GameTextLine(Units, 11)) { Resource = BuildingCatalog.OtherSupplyOf(type)!.Value },
                        Line(section, line),
                    ],
                    Rows = [SuppliesRow, SuppliesRow, WorkshopRow],
                };
            }
            if (type is BuildingCatalog.HuntingLodge or BuildingCatalog.ReedGatherer or BuildingCatalog.WoodCutter)
                return report with
                {
                    Text = [new ReportLine(new GameTextLine(section, type != BuildingCatalog.HuntingLodge ? StoredReeds : StoredMeat), building.Goods, new GameTextLine(Units, 11))
                            { Resource = BuildingCatalog.ResourceOf(building.Type) }, Line(section, staffLine)],
                    Rows = type switch
                    {
                        BuildingCatalog.HuntingLodge => [SuppliesRow, WorkshopRow],
                        BuildingCatalog.ReedGatherer => [ReedsRow, ProducerRow],
                        _                            => [ProductionRow, ProducerRow],
                    },
                    Output = type == BuildingCatalog.HuntingLodge ? 0 : BuildingCatalog.ResourceOf(type),
                    Below  = type == BuildingCatalog.HuntingLodge ? [] : [Line(section, 1)], BelowFrom = ProducerTexts,
                };
            if (!BuildingCatalog.IsMine(type) && type != BuildingCatalog.ClayPit && BuildingCatalog.MaterialOf(type) == null)
                return report with { Text = [Line(section, 1)] };

            int percent = type == BuildingCatalog.GoldMine ? building.Progress / 2 : building.Progress * 100 / Industry.ProgressFor(type);
            var work = new List<ReportLine> { new(new GameTextLine(section, ProductionIs), $"{percent}%", new GameTextLine(section, Complete)) };
            var other = BuildingCatalog.OtherSupplyOf(type);
            if (BuildingCatalog.MaterialOf(type) is { } material)
            {
                var stored = type == BuildingCatalog.CattleRanch ? new GameTextLine(Resources, material) : new GameTextLine(section, other != null ? StoredFirst : StoredMaterial);
                work.Add(new ReportLine(stored, building.Goods, new GameTextLine(Units, 11)) { Resource = material });
                if (other != null)
                    work.Add(new ReportLine(new GameTextLine(section, StoredOther), building.OtherGoods, new GameTextLine(Units, 11)) { Resource = other.Value });
                if (type != BuildingCatalog.CattleRanch && staff > 0 && building.Goods == 0 && building.Progress == 0) staffLine = NoMaterial;
                else if (staff > 0 && other != null && building.OtherGoods == 0) staffLine = NoOther;
            }
            work.Add(Line(section, staffLine));
            int[] rows = type == BuildingCatalog.CattleRanch ? [ProductionRow, StrawRow, ProducerRow] : work.Count switch
            {
                2 => [ProductionRow, ProducerRow],
                3 => [WorkshopProductionRow, SuppliesRow, WorkshopRow],
                _ => [WorkshopProductionRow, SuppliesRow, SuppliesRow, WorkshopRow],
            };
            return report with
            {
                Text   = work, Rows = rows, Output = BuildingCatalog.ResourceOf(type),
                Below  = rows[0] == ProductionRow ? [Line(section, 1)] : [], BelowFrom = ProducerTexts, // the workshops have no room for it
            };
        }

        // Where the texts of the buildings that produce something and of those that send someone go, as in the original.
        private const int WorkshopProductionRow = 40, SuppliesRow = 60, WorkshopRow = 86, ProductionRow = 44, ReedsRow = 54, ProducerRow = 70, StrawRow = 100;
        private const int ShipRow = 40, WharfRow = 76, StoredWoodRow = 44, ShipProgressRow = 62, ShipwrightRow = 86; // the panels of the shore are short
        private const int ServiceRow = 56, TextHeight = 16, TheftsRow = 104, ProducerTexts = 113;

        /// <summary>What keeps people from crossing on the other bank, if this side is fine.</summary>
        private static int? WorryAbout(CityScene scene, Building landing)
        {
            const int alone = 1, withoutRoad = 2, withoutWorkers = 3;
            if (!landing.HasRoad) return null;
            if (landing.Other <= 0) return alone;
            var other = scene.City.Building(landing.Other);
            return !other.HasRoad ? withoutRoad : other.Workers == 0 ? withoutWorkers : null;
        }

        /// <summary>Where the soldiers come from, or that nobody wants to be one.</summary>
        private static Report AboutFort(Company company)
        {
            const int fort = 89, cursed = 1, purpose = 2;
            return new Report(new GameTextLine(fort, 0), [Line(fort, company.IsCursed ? cursed : purpose)], []);
        }

        /// <summary>What the recruiter has, and whether that is enough to train someone.</summary>
        private static ReportLine[] AboutTraining(CityScene scene, Building recruiter, int section, int staff)
        {
            const int weapons = 2, chariots = 13, nobodyWorks = 3, noRequests = 4, withoutWeapons = 5, withWeapons = 9;
            int pace = staff switch { >= 100 => 0, >= 50 => 1, >= 25 => 2, _ => 3 };
            int line = staff == 0 ? nobodyWorks
                : scene.City.OwnCompanies().All(company => company.Wanted == Recruit.None) && !Sentries.WithoutGuard(scene.City).Any() ? noRequests
                : (recruiter.Goods > 0 ? withWeapons : withoutWeapons) + pace;
            var stock = new ReportLine(recruiter.Goods / Carts.Load, new GameTextLine(section, weapons)) { Resource = BuildingCatalog.Weapons };
            return recruiter.OtherGoods == 0 ? [stock, Line(section, line)]
                : [stock, new ReportLine(recruiter.OtherGoods / Carts.Load, new GameTextLine(section, chariots)) { Resource = BuildingCatalog.Chariot }, Line(section, line)];
        }

        /// <summary>The foreman tells how the works go or what is missing, and then how far they are.</summary>
        private static Report ForemanSays(int line, MonumentAccount account, params ReportLine[] stock)
        {
            const int foreman = 12;
            return new Report(new GameTextLine(Foreman, foreman), [Line(Foreman, line)], stock) { Progress = [.. account.Lines()] };
        }

        private static Report AboutObelisk(CityScene scene, Building building)
        {
            const int noMasonsGuild = 14, noCarpentersGuild = 16, noMasons = 18, noCarpenters = 20, raising = 42, carving = 43, complete = 44;
            var works = new Obelisks(scene, new Walking(scene), new Storage(scene));
            int line  = building.Stage >= Obelisk.Carved ? complete
                : !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : !Has(BuildingCatalog.CarpentersGuild) ? noCarpentersGuild
                : IsMissing(Monuments.Carpenter) ? noCarpenters
                : IsMissing(Monuments.Stonemason) ? noMasons
                : Obelisks.WorkerFor(building) == Monuments.Carpenter ? raising : carving;
            return ForemanSays(line, new MonumentAccount(Obelisk.OfType(building.Type)!.Number, building.Stage, []));

            bool Has(int guild)       => scene.City.Buildings().Any(b => b.Type == guild);
            bool IsMissing(int worker) => works.Needs(worker) && !works.HasWorker(worker);
        }

        private static Report AboutSphinx(CityScene scene)
        {
            const int noMasonsGuild = 14, noCarpentersGuild = 16, noMasons = 18, noCarpenters = 20, rough = 45, fine = 46, painting = 47, complete = 48;
            const int fineFrom = 7, paintingFrom = 13;
            var works = new Sphinxes(scene, new Walking(scene));
            int stage = scene.City.SphinxStage;
            int line  = stage >= Sphinx.Finished ? complete
                : !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : !Has(BuildingCatalog.CarpentersGuild) ? noCarpentersGuild
                : IsMissing(Monuments.Stonemason) ? noMasons
                : IsMissing(Monuments.Carpenter) ? noCarpenters
                : stage < fineFrom ? rough : stage < paintingFrom ? fine : painting;
            return ForemanSays(line, new MonumentAccount(Sphinx.Number, works.Progress, []));

            bool Has(int guild)        => scene.City.Buildings().Any(b => b.Type == guild);
            bool IsMissing(int worker) => works.Needs(worker) && !works.HasWorker(worker);
        }

        private static Report AboutAbuSimbel(CityScene scene, Building part)
        {
            const int noMasonsGuild = 14, noCarpentersGuild = 16, noMasons = 18, noCarpenters = 20, working = 141, complete = 142, noWay = 149;
            var walking = new Walking(scene);
            var works   = new AbuSimbelWorks(scene, walking, new Sleds(scene, walking, new Storage(scene)));
            var whole   = works.WholeOf(part);
            int line = AbuSimbelWorks.IsDone(whole) ? complete
                : works.RoadTo(whole) == null ? noWay
                : AbuSimbelWorks.Needs(whole, Monuments.Stonemason) ? WhatIsMissing(BuildingCatalog.StonemasonsGuild, Monuments.Stonemason, noMasonsGuild, noMasons)
                : WhatIsMissing(BuildingCatalog.CarpentersGuild, Monuments.Carpenter, noCarpentersGuild, noCarpenters);
            return ForemanSays(line, new MonumentAccount(AbuSimbel.Number, works.ProgressOf(whole), []));

            int WhatIsMissing(int guild, int worker, int noGuild, int nobody)
            {
                var guilds = scene.City.Buildings().Where(b => b.Type == guild).ToArray();
                return guilds.Length == 0 ? noGuild : guilds.All(b => b.Workers == 0) && !scene.City.Figures().Any(f => f.Type == worker) ? nobody : working;
            }
        }

        private static Report AboutAlexandrian(CityScene scene, Building part)
        {
            const int noCamp = 13, noMasonsGuild = 14, noCarpentersGuild = 16, noPeasants = 17, noMasons = 18, noCarpenters = 20, noGranite = 25, noMarble = 26, noCopper = 29, marbleIsKept = 101, graniteIsKept = 102, copperIsKept = 104, noWay = 149;
            var (walking, storage) = (new Walking(scene), new Storage(scene));
            var works = new AlexandrianWorks(scene, walking, new Sleds(scene, walking, storage));
            var whole = works.WholeOf(part);
            var kind  = AlexandrianWorks.KindOf(whole);
            int stage = whole.PartStage;
            int progress = kind == AlexandrianMonument.Pharos
                ? stage switch { 0 => 133, 1 => 134, < 4 => 135, 4 => 136, < 7 => 137, 7 => 138, 8 => 139, _ => 140 }
                : kind == AlexandrianMonument.Library
                ? stage switch { < 3 => 114, < 6 => 115, < 9 => 116, < 12 => 117, < 16 => 118, < 20 => 119, 20 => 120, _ => 121 }
                : stage switch { 0 => 123, < 6 => 124, < 9 => 125, < 12 => 126, < 14 => 127, < 17 => 128, 17 => 129, 18 => 130, _ => 131 };
            int line = AlexandrianWorks.IsDone(whole) ? progress
                : AlexandrianWorks.RoadTo(whole) == null ? noWay
                : works.MissingFor(whole) is { } material && (scene.City.Commerce.IsStockpiled(material) || storage.StockFor(StoreUsers.Monuments, material) < Sleds.Units) ? (material, scene.City.Commerce.IsStockpiled(material)) switch
                {
                    (BuildingCatalog.Granite, var isKept) => isKept ? graniteIsKept : noGranite,
                    (BuildingCatalog.Copper, var isKept)  => isKept ? copperIsKept : noCopper,
                    (_, var isKept)                       => isKept ? marbleIsKept : noMarble,
                }
                : (AlexandrianWorks.IsClearing(whole) || AlexandrianWorks.Needs(whole, Monuments.Stonemason)) && !Has(BuildingCatalog.WorkCamp) ? noCamp
                : (AlexandrianWorks.IsClearing(whole) || AlexandrianWorks.Needs(whole, Monuments.Stonemason)) && !Works(BuildingCatalog.WorkCamp, Farming.Peasant) ? noPeasants
                : AlexandrianWorks.Needs(whole, Monuments.Stonemason) && !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : AlexandrianWorks.Needs(whole, Monuments.Stonemason) && !Works(BuildingCatalog.StonemasonsGuild, Monuments.Stonemason) ? noMasons
                : AlexandrianWorks.Needs(whole, Monuments.Carpenter) && !Has(BuildingCatalog.CarpentersGuild) ? noCarpentersGuild
                : AlexandrianWorks.Needs(whole, Monuments.Carpenter) && !Works(BuildingCatalog.CarpentersGuild, Monuments.Carpenter) ? noCarpenters
                : progress;
            return ForemanSays(line, works.AccountOf(whole));

            bool Has(int type) => scene.City.Buildings().Any(b => b.Type == type);
            bool Works(int type, int figure) => scene.City.Buildings().Any(b => b.Type == type && b.Workers > 0) || scene.City.Figures().Any(f => f.Type == figure);
        }

        private static Report AboutSunTemple(CityScene scene, Building part)
        {
            const int noCamp = 13, noMasonsGuild = 14, noCarpentersGuild = 16, noPeasants = 17, noMasons = 18, noCarpenters = 20, noSandstone = 24,
                clearing = 53, raising = 54, carving = 55, building = 56, complete = 57;
            var (walking, storage) = (new Walking(scene), new Storage(scene));
            var temples    = new SunTemples(scene, walking, storage, new Sleds(scene, walking, storage));
            var temple     = temples.WholeOf(part);
            bool isCarved  = (temple.TempleWorks & TempleWorks.Obelisk) != 0;
            bool isRaising = !isCarved && SunTemples.IsObeliskFor(temple, Monuments.Carpenter);
            int line = temples.IsDone(temple) ? complete
                : !Has(BuildingCatalog.WorkCamp) ? noCamp
                : !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : !isCarved && !Has(BuildingCatalog.CarpentersGuild) ? noCarpentersGuild
                : !Works(BuildingCatalog.WorkCamp) ? noPeasants
                : isRaising && !Works(BuildingCatalog.CarpentersGuild) ? noCarpenters
                : !isRaising && !Works(BuildingCatalog.StonemasonsGuild) ? noMasons
                : temples.WaitsForSandstone(temple) && storage.StockFor(StoreUsers.Monuments, BuildingCatalog.Sandstone) == 0 ? noSandstone
                : isCarved ? building
                : (temple.TempleWorks & TempleWorks.ClearedYard) == 0 ? clearing
                : isRaising ? raising : carving;
            return ForemanSays(line, temples.AccountOf(temple));

            bool Has(int type)   => scene.City.Buildings().Any(b => b.Type == type);
            bool Works(int type) => scene.City.Buildings().Any(b => b.Type == type && b.Workers > 0);
        }

        private static Report AboutTomb(CityScene scene, Building part)
        {
            const int noCamp = 13, noMasonsGuild = 14, noPeasants = 17, noMasons = 18, noArtisansGuild = 105, noArtisans = 106, noLamps = 143, working = 144, noProvisions = 145, ready = 146, lamps = 147, noWay = 148;
            var (walking, storage) = (new Walking(scene), new Storage(scene));
            var tombs    = new RoyalTombs(scene, walking, new Sleds(scene, walking, storage));
            var whole    = tombs.WholeOf(part);
            int progress = tombs.ProgressOf(whole);
            bool needsMasons = tombs.HasRooms(whole, RoomStage.Digging), needsArtisans = tombs.HasRooms(whole, RoomStage.Plastering) || tombs.HasRooms(whole, RoomStage.Painting);
            int line = RoyalTombs.IsDone(whole) ? ready
                : progress == 100 ? scene.City.Provisions.AreComplete ? ready : noProvisions
                : tombs.RoadTo(whole) == null ? noWay
                : !Has(BuildingCatalog.WorkCamp) ? noCamp
                : !Works(BuildingCatalog.WorkCamp) && !IsOut(Farming.Peasant) ? noPeasants
                : tombs.IsDark(whole) ? noLamps
                : needsMasons && !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : needsMasons && !Works(BuildingCatalog.StonemasonsGuild) && !IsOut(Monuments.Stonemason) ? noMasons
                : needsArtisans && !Has(BuildingCatalog.ArtisansGuild) ? noArtisansGuild
                : needsArtisans && !Works(BuildingCatalog.ArtisansGuild) && !IsOut(RoyalTombs.Artisan) ? noArtisans
                : working;
            return ForemanSays(line, new MonumentAccount(tombs.NumberOf(whole), progress, []), new ReportLine(new GameTextLine(Foreman, lamps), whole.Lamps) { Resource = BuildingCatalog.Lamps });

            bool Has(int type)   => scene.City.Buildings().Any(b => b.Type == type);
            bool Works(int type) => scene.City.Buildings().Any(b => b.Type == type && b.Workers > 0);
            bool IsOut(int type) => scene.City.Figures().Any(f => f.Type == type);
        }

        private static Report AboutMausoleum(CityScene scene, Building part)
        {
            const int noCamp = 13, noMasonsGuild = 14, noCarpentersGuild = 16, noPeasants = 17, noMasons = 18, noCarpenters = 20, noSandstone = 24, building = 59, complete = 60;
            var (walking, storage) = (new Walking(scene), new Storage(scene));
            var mausoleums = new Mausoleums(scene, walking, storage, new Sleds(scene, walking, storage));
            var whole      = mausoleums.WholeOf(part);
            bool needsMasons = (whole.MausoleumWorks & MausoleumWorks.Walls) == 0, needsCarpenters = Mausoleums.NeedsScaffolds(whole);
            int line = mausoleums.IsDone(whole) ? complete
                : !Has(BuildingCatalog.WorkCamp) ? noCamp
                : needsMasons && !Has(BuildingCatalog.StonemasonsGuild) ? noMasonsGuild
                : needsCarpenters && !Has(BuildingCatalog.CarpentersGuild) ? noCarpentersGuild
                : !Works(BuildingCatalog.WorkCamp) ? noPeasants
                : needsMasons && !Works(BuildingCatalog.StonemasonsGuild) ? noMasons
                : needsCarpenters && !Works(BuildingCatalog.CarpentersGuild) ? noCarpenters
                : mausoleums.WaitsForSandstone(whole) && storage.StockFor(StoreUsers.Monuments, BuildingCatalog.Sandstone) == 0 ? noSandstone
                : building;
            return ForemanSays(line, mausoleums.AccountOf(whole));

            bool Has(int type)   => scene.City.Buildings().Any(b => b.Type == type);
            bool Works(int type) => scene.City.Buildings().Any(b => b.Type == type && b.Workers > 0);
        }

        /// <summary>The foreman tells how the work goes, or what it is missing.</summary>
        private static Report AboutMonument(CityScene scene, Building part)
        {
            const int noCamp = 13, noPeasants = 17;
            var storage   = new Storage(scene);
            var walking   = new Walking(scene);
            var pyramids  = new PyramidWorks(scene, walking, new Sleds(scene, walking, storage));
            var buildings = scene.City.Buildings().ToArray();
            var door      = pyramids.DoorOf(part);
            var plan      = pyramids.PlanOf(door);
            bool isLeveled = !pyramids.IsBeingLeveled(door);
            int line = !isLeveled || !pyramids.IsDone(door)
                ? !Has(BuildingCatalog.WorkCamp) ? noCamp : !Works(BuildingCatalog.WorkCamp) ? noPeasants : plan is Pyramid ? AboutPyramid() : AboutMastaba()
                : plan is Pyramid ? 38 : 41;
            return ForemanSays(line, pyramids.AccountOf(door));

            int AboutMastaba()
            {
                const int clearing = 4, noGuild = 15, noBricklayers = 19, noBricks = 27, clearingWithoutBricks = 39, fine = 40;
                bool hasBricks = IsInStock(plan.Materials[0]);
                return !isLeveled ? hasBricks ? clearing : clearingWithoutBricks
                    : !Has(BuildingCatalog.BricklayersGuild) ? noGuild
                    : !Works(BuildingCatalog.BricklayersGuild) ? noBricklayers
                    : hasBricks ? fine : noBricks;
            }

            int AboutPyramid()
            {
                const int clearing = 3, trenches = 5, water = 6, draining = 7, cutting = 8, filling = 9, roofing = 11,
                    noMasonsGuild = 14, noBricklayersGuild = 15, noCarpenters = 16, noMasons = 18, noBricklayers = 19, noCarpentersToday = 20,
                    waitingForCarpenter = 21, noStone = 22, noLimestone = 23, noBricks = 27, noWood = 28;
                // Each kind has three lines of its own: the ground is cleared, all goes well, and there is only the fine work left.
                int own = !plan.IsSmoothed ? 36 : plan.Materials.Contains(BuildingCatalog.Bricks) ? 33 : 30, fine = own + 1, smoothing = own + 2;
                if (!isLeveled)
                    return pyramids.GroundOf(door) switch
                    {
                        GroundStage.Paved or GroundStage.Trenched => trenches,
                        GroundStage.Flooded => water,
                        GroundStage.Drained => draining,
                        GroundStage.Filled  => filling,
                        GroundStage.Smooth  => cutting,
                        GroundStage.Tomb    => roofing,
                        _                   => plan.Materials.All(IsInStock) ? clearing : own,
                    };
                var needed = plan.Materials.Where(material => pyramids.Needs(door, material)).ToArray();
                bool isSmoothing = needed.Length == 0;
                foreach (int guild in isSmoothing ? [BuildingCatalog.StonemasonsGuild] : needed.Select(MonumentPlan.GuildFor).Distinct())
                {
                    bool isOfMasons = guild == BuildingCatalog.StonemasonsGuild;
                    if (!Has(guild)) return isOfMasons ? noMasonsGuild : noBricklayersGuild;
                    if (!Works(guild)) return isOfMasons ? noMasons : noBricklayers;
                }
                if (isSmoothing) return smoothing;
                if (pyramids.NeedsRamp(door))
                    return !Has(BuildingCatalog.CarpentersGuild) ? noCarpenters
                        : !Works(BuildingCatalog.CarpentersGuild) ? noCarpentersToday
                        : !buildings.Any(b => b.Type == BuildingCatalog.CarpentersGuild && b.Goods > 0) && !IsInStock(BuildingCatalog.Wood) ? noWood : waitingForCarpenter;
                return needed.Where(material => !IsInStock(material)).Select(material => (int?)(material switch
                {
                    BuildingCatalog.Bricks    => noBricks,
                    BuildingCatalog.Limestone => noLimestone,
                    _                         => noStone,
                })).FirstOrDefault() ?? fine;
            }

            bool Has(int type)   => buildings.Any(b => b.Type == type);
            bool Works(int type) => buildings.Any(b => b.Type == type && b.Workers > 0);
            bool IsInStock(int resource) => buildings.Any(b => b.Type == BuildingCatalog.StorageYard && storage.StockOf(b, resource) > 0);
        }

        private const int Plains = 177, IsIrrigated = 0, IsDry = 1, MonthNames = 160, FarmTexts = 158;

        private static Report AboutFarm(CityScene scene, Building farm, Report report, int section)
        {
            const int worked = 6, notWorked = 5, nextFlood = 2, needsLaborers = 5, hasLaborers = 6;
            bool hasPeople = farm.DaysOfWork > 0 || farm.Workers > 0;
            // Laborers from the camps work the fields of the flood plain.
            return report with
            {
                Output = BuildingCatalog.ResourceOf(farm.Type),
                Inset  = [Line(Plains, hasPeople ? hasLaborers : needsLaborers)],
                Text   = [Growth(scene, farm, section), Line(section, hasPeople ? worked : notWorked)],
                Rows   = [ProductionRow, ProducerRow],
                Below  = Prospects(farm, section, new ReportLine(new GameTextLine(Plains, nextFlood), new GameTextLine(MonthNames, Flood.MonthIn(scene.City)))),
                BelowFrom = FarmTexts,
            };
        }

        private static ReportLine Growth(CityScene scene, Building farm, int section) =>
            new(new GameTextLine(section, ProductionIs), $"{farm.Progress * 100 / Farming.Ripe}%", new GameTextLine(section, Complete),
                new GameTextLine(section, LandIs), $"{Farming.FertilityOf(scene, farm)}%", new GameTextLine(section, Fertile));

        private static ReportLine[] Prospects(Building farm, int section, ReportLine whenNext) =>
            [whenNext, Line(Plains, farm.IsIrrigated ? IsIrrigated : IsDry), new ReportLine(string.Empty), Line(section, 1)];


        /// <summary>It has workers of its own, and a month for the harvest.</summary>
        private static Report AboutMeadowFarm(CityScene scene, Building farm, Report report, int section, int staff)
        {
            const int nextHarvest = 14;
            return report with
            {
                Output = BuildingCatalog.ResourceOf(farm.Type),
                Text   = [Growth(scene, farm, section), Line(section, staff == 0 ? NoStaff : RoundsLine(staff) - RoundsLine(100) + FirstStaffLine)],
                Rows   = [ProductionRow, ProducerRow],
                Below  = Prospects(farm, section, new ReportLine(new GameTextLine(section, nextHarvest), new GameTextLine(MonthNames, Farming.NextHarvest(farm.Type, scene.City.CurrentMonth)))),
                BelowFrom = FarmTexts,
            };
        }

        private static Report AboutYard(CityScene scene, Building yard, Report report)
        {
            const int isFull = 13, isGettingFull = 14, perRow = 3;
            int section = Sections[yard.Type];
            var spaces  = new Storage(scene).SpacesOf(yard).ToArray();
            var stocks  = spaces.Where(s => s.Goods > 0).GroupBy(s => s.Stored).OrderBy(s => s.Key).Select(s => (s.Key, s.Sum(space => space.Goods))).ToArray();
            var (text, below) = (new List<ReportLine>(), new List<ReportLine>());
            if (stocks.Length == 0) text.Add(Line(section, EmptyYard));
            else if (spaces.All(s => s.Goods >= Storage.Capacity)) below.Add(Line(section, isFull));
            else if (spaces.All(s => s.Goods > 0)) below.Add(Line(section, isGettingFull));
            return report with { Text = text, Below = below, Inset = [.. report.Inset, AboutMan(scene, yard)], Stocks = stocks.Chunk(perRow).ToArray(), NamesStocks = true };
        }

        /// <summary>What the man of a storage yard or granary is up to.</summary>
        private static ReportLine AboutMan(CityScene scene, Building store)
        {
            const int isReady = 15, isTaking = 16, isReturning = 17, isGetting = 33;
            int line = store.Walker == 0 ? isReady : Industry.IsGetting(scene.City.Figure(store.Walker)) ? isGetting
                : scene.City.Figure(store.Walker).Amount > 0 ? isTaking : isReturning;
            return Line(Sections[BuildingCatalog.StorageYard], line);
        }

        /// <summary>Without a palace that has workers nobody pays taxes.</summary>
        private static int CollectorsLine(SavedCity city, int staff)
        {
            const int noPalace = 11, idlePalace = 12;
            var palaces = city.Buildings().Where(b => BuildingCatalog.IsPalace(b.Type)).ToList();
            return palaces.Count == 0 ? noPalace : palaces.All(b => b.Workers == 0) ? idlePalace : RoundsLine(staff) + 1;
        }

        private static ReportLine[] Thefts(SavedCity city, int section) =>
            [new(city.RecentRobberies, new GameTextLine(section, 10)), new(city.Accounts.ThisYear(Entry.Theft), new GameTextLine(section, 11))];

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
