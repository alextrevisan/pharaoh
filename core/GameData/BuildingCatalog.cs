using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>What a building does for a living, in the order the original divides the workers.</summary>
    public enum Sector : sbyte
    {
        None = -1, Food, Industry, Entertainment, Religion, Education, Health, Infrastructure, Government, Military,
    }

    /// <summary>What the ground must have for a building to fit there.</summary>
    public enum Site { Anywhere, Groundwater, NearWater, NearRock, NearAnyRock, NearOre, NearTrees, NearMarsh, Crossing, Farmland, PavedRoad, Road, Shore, River, ThickWall, Bank }

    /// <summary>A kind of building. The type is its number in saved games, texts and price tables.</summary>
    public sealed record BuildingKind(int Type, int Size, GameImage Image, Sector Sector = Sector.None,
        Site Site = Site.Anywhere)
    {
        /// <summary>Cells to the south; Size are those to the east.</summary>
        public int Rows { get; init; } = Size;

        public bool IsMonument => MonumentPlan.OfType(Type) != null || Mausoleum.OfType(Type) != null || RoyalTomb.OfType(Type) != null || Type is SunTemple.Type or Sphinx.Type or AbuSimbel.Type || AlexandrianMonument.OfType(Type) != null;
        /// <summary>The player is told if there is no road, which may be two cells away for a shrine. Nothing is said about a temple complex.</summary>
        public bool NeedsRoad => !TempleComplex.Has(Type) && (Sector != Sector.None || Site == Site.Farmland || IsShrine || BuildingCatalog.IsMansion(Type));
        public bool IsShrine => Type is >= BuildingCatalog.FirstShrine and < BuildingCatalog.FirstShrine + BuildingCatalog.Gods;
    }

    /// <summary>The square buildings, measured in saved games of the original. Houses are not here.</summary>
    public static class BuildingCatalog
    {
        /// <summary>What a building on fire turns into.</summary>
        public const int BurningRuin = 99;
        /// <summary>The fire of a neighbor does not reach these.</summary>
        internal static readonly HashSet<int> Fireproof =
        [
            38, 39, 40, 41, 42, 43, 44, 45, 54, 56, 57, 58, 59, 80, 82, 83, 88, 89, 90, 92,
            93, 99, 116, 117, 118, 119, 120, 121, 122, 123, 124, 125, 126, 127, 128, 129, 130, 131, 132, 133, 134, 139,
            170, 171, 172, 173, 197, 198, 200, 201, 202, 208, 214,
            183, 207, 210, 213, 215, 218, 219, 220, 222, 225, 227, 228, 229, 230, 234, 235, 236, // monuments
        ];

        public const int Recruiter = 95, Weaponsmith = 112, HuntingLodge = 115, Granary = 71, Bazaar = 70, Firehouse = 167, Architect = 81, Well = 92,
            Roadblock = 138, LowBridge = 82, WaterSupply = 180, WaterLift = 90, Ditch = 8, Booth = 31, JugglerSchool = 36, GoldMine = 161, Police = 55, Courthouse = 184, ClayPit = 109,
            Potter = 114, Dock = 75, FishingWharf = 76, Shipwright = 74, TransportWharf = 181, WarshipWharf = 182, Ferry = 136, StorageYard = 72, StorageSpace = 73, FigFarm = 196, WorkCamp = 199,
            BarleyFarm = 100, FlaxFarm = 101, GrainFarm = 102, LettuceFarm = 103, PomegranateFarm = 104, ChickpeaFarm = 105,
            Brewery = 110, ReedGatherer = 195, PapyrusMaker = 203, ScribalSchool = 51, BricklayersGuild = 178, CarpentersGuild = 177, StonemasonsGuild = 179, Bandstand = 30, Conservatory = 34, Apothecary = 46, Physician = 206, Garden = 39, Plaza = 38,
            SmallStatue = 41, MediumStatue = 42, LargeStatue = 43, FestivalSquare = 209,
            Wall = 169, Tower = 173, Gatehouse = 202,
            WoodCutter = 108, Brickworks = 204, ChariotMaker = 205, Academy = 94,
            CopperMine = 217, GemMine = 162, GraniteQuarry = 216, StoneQuarry = 106, LimestoneQuarry = 107, SandstoneQuarry = 221, Weaver = 111, Jeweler = 113;

        /// <summary>The first temple and the first shrine. Those of the other gods follow, in the order of the gods.</summary>
        public const int FirstTemple = 60, FirstComplex = 65, LastComplex = 69, FirstShrine = 140, Gods = 5;

        /// <summary>Each part of a monument, and the way into the site.</summary>
        public const int Monument = 183, MonumentEntry = 215, Mausoleum = 222, SmallTomb = 229, MediumTomb = 234, LargeTomb = 235, GrandTomb = 236, Pharos = 228, Caesareum = 227, GreatLibrary = 225;
        /// <summary>The workshops of the royal tombs.</summary>
        public const int ArtisansGuild = 231, LampMaker = 232, PaintMaker = 233, HennaFarm = 224;
        /// <summary>Of the menus only: a medium mastaba has the same number as a small one everywhere else.</summary>
        public const int MediumMonument = 10183;

        internal const int RoadblockImage = 815;
        public const int TaxCollector = 86;
        public const int FirstPalace = 187, LastPalace = 189;
        public const int CattleRanch = 194;
        public const int FirstMansion = 77, LastMansion = 79;
        public const int SenetHouse = 32, Pavilion = 33, DanceSchool = 35, Mortuary = 47, Dentist = 49, Library = 53, Zoo = 226;

        /// <summary>A part of a pyramid or a mastaba, the way into its site, or a piece of its causeway.</summary>
        public static bool IsOfMonument(int type) => type is Monument or MonumentEntry || Causeway.Has(type);

        /// <summary>It changes the ground and is not a building once it is there.</summary>
        public static bool IsGround(int type) => type is Garden or Plaza or Wall or Ditch;

        public static bool IsFarm(int type) => type is FigFarm or HennaFarm or >= BarleyFarm and <= ChickpeaFarm;

        // Numbers of the resources.
        private const int Grain = 1, Meat = 2, Lettuce = 3, Chickpeas = 4, Pomegranates = 5, Figs = 6, Fish = 7, Clay = 11, Pottery = 13,
            Barley = 14, Beer = 15, Flax = 16, Linen = 17, Gems = 18, Luxuries = 19, Reeds = 22, Papyrus = 23;
        public const int Copper = 29;
        public const int GameMeat = 8, Gold = 21, Straw = 9, Weapons = 10, Bricks = 12, Wood = 20, Stone = 24, Limestone = 25, Granite = 26, Chariot = 28, Sandstone = 30, Oil = 31, Henna = 32, Paint = 33, Lamps = 34, Marble = 35;

        /// <summary>The resource a building makes, or zero.</summary>
        public static int ResourceOf(int type) => type switch
        {
            FigFarm      => Figs,
            GrainFarm    => Grain,
            LettuceFarm  => Lettuce,
            ChickpeaFarm => Chickpeas,
            PomegranateFarm => Pomegranates,
            BarleyFarm   => Barley,
            FlaxFarm     => Flax,
            CattleRanch  => Meat,
            Brewery      => Beer,
            HuntingLodge => GameMeat,
            FishingWharf => Fish,
            ClayPit      => Clay,
            Potter       => Pottery,
            GoldMine     => Gold,
            CopperMine   => Copper,
            GemMine      => Gems,
            GraniteQuarry => Granite,
            StoneQuarry  => Stone,
            LimestoneQuarry => Limestone,
            SandstoneQuarry => Sandstone,
            Weaver       => Linen,
            Jeweler      => Luxuries,
            ReedGatherer => Reeds,
            PapyrusMaker => Papyrus,
            Weaponsmith  => Weapons,
            WoodCutter   => Wood,
            Brickworks   => Bricks,
            ChariotMaker => Chariot,
            HennaFarm    => Henna,
            PaintMaker   => Paint,
            LampMaker    => Lamps,
            _            => 0,
        };

        /// <summary>Takes from the land what only some cities have. Gold has a permission of its own.</summary>
        public static bool IsRaw(int type) => type != GoldMine && ResourceOf(type) != 0 && MaterialOf(type) == null;

        /// <summary>The resource a workshop or school needs, or null for the other buildings.</summary>
        public static int? MaterialOf(int type) => type switch
        {
            Potter  => Clay,
            Brewery => Barley,
            PapyrusMaker => Reeds,
            ScribalSchool => Papyrus,
            Weaponsmith => Copper,
            Weaver  => Flax,
            Jeweler => Gems,
            Brickworks => Clay,
            ChariotMaker => Wood,
            CarpentersGuild => Wood,
            ArtisansGuild => Paint,
            PaintMaker => Henna,
            LampMaker => Oil,
            CattleRanch => Straw,
            SenetHouse => Beer,
            Zoo => GameMeat,
            Mortuary => Linen,
            Library => Papyrus,
            _       => null,
        };

        /// <summary>Takes stones or metals out of the rocks.</summary>
        public static bool IsMine(int type) => type is GoldMine or CopperMine or GemMine or StoneQuarry or LimestoneQuarry or GraniteQuarry or SandstoneQuarry;

        public static bool IsPalace(int type) => type is >= FirstPalace and <= LastPalace;
        public static bool IsMansion(int type) => type is >= FirstMansion and <= LastMansion;

        /// <summary>What others bring to the building, for it to work or to give to its people. Null if nothing.</summary>
        public static int? SupplyOf(int type) => type switch { Recruiter => Weapons, Shipwright => Wood, _ => MaterialOf(type) };
        /// <summary>How much it keeps of each thing that others bring.</summary>
        public static int RoomForSupplies(int type) => type switch { SenetHouse or ScribalSchool => 300, Mortuary or Library => 500, _ => 200 };
        /// <summary>The second thing that some of them need.</summary>
        public static int? OtherSupplyOf(int type) => type switch { Recruiter => Chariot, Brickworks => Straw, LampMaker => Pottery, ArtisansGuild => Clay, Zoo => Straw, _ => null };

        /// <summary>Grain comes with straw.</summary>
        public static bool Makes(int type, int resource) => ResourceOf(type) == resource || type == GrainFarm && resource == Straw;
        public static bool Uses(int type, int resource) => MaterialOf(type) == resource || type != Recruiter && OtherSupplyOf(type) == resource;

        /// <summary>The god of a temple, a shrine or a temple complex, from 0, or null for the other buildings.</summary>
        public static int? GodOf(int type) => type switch
        {
            >= FirstTemple and < FirstTemple + Gods => type - FirstTemple,
            >= FirstComplex and < FirstComplex + Gods => type - FirstComplex,
            >= FirstShrine and < FirstShrine + Gods => type - FirstShrine,
            _                                       => null,
        };

        private static readonly BuildingKind[] Kinds =
        [
            // The stages. The rest of their squares is over the roads of a crossing.
            General(Booth, 2, 1094, Sector.Entertainment, Site.Crossing), General(Bandstand, 3, 1096, Sector.Entertainment, Site.Crossing),
            General(Pavilion, 4, 1099, Sector.Entertainment, Site.Crossing),
            General(JugglerSchool, 2, 1071, Sector.Entertainment), General(Conservatory, 3, 1070, Sector.Entertainment),
            General(DanceSchool, 4, 1069, Sector.Entertainment), General(SenetHouse, 4, 1100, Sector.Entertainment),
            new(Zoo, 6, new GameImage("Expansion", 851), Sector.Entertainment),
            General(FestivalSquare, 5, Venues.FirstOfSquare, Sector.None, Site.Crossing),
            Statue(SmallStatue, 1), Statue(MediumStatue, 2), Statue(LargeStatue, 3),
            General(Garden, 1, Beautification.FirstGarden), General(Plaza, 1, Beautification.FirstPlaza, Sector.None, Site.PavedRoad),
            General(Apothecary, 1, 1260, Sector.Health), General(Mortuary, 2, 1286, Sector.Health),
            General(Dentist, 1, 1273, Sector.Health), General(Physician, 2, 1299, Sector.Health),
            General(WaterSupply, 2, 1344, Sector.Health, Site.Groundwater), General(Well, 1, 1340, Sector.None, Site.Groundwater),
            General(ScribalSchool, 2, 1205, Sector.Education), General(Library, 3, 1186, Sector.Education),
            General(60, 3, 2675, Sector.Religion), General(61, 3, 2714, Sector.Religion),
            General(62, 3, 2701, Sector.Religion), General(63, 3, 2688, Sector.Religion), General(64, 3, 2727, Sector.Religion),
            .. Enumerable.Range(0, Gods).Select(god => new BuildingKind(FirstComplex + god, TempleComplex.HallSize, TempleComplex.HallOf(god, 0, false, 0), Sector.Religion)),
            new(TempleComplex.Altar, 1, TempleComplex.HallOf(0, 2, false, TempleComplex.HasAltar)), new(TempleComplex.Oracle, 1, TempleComplex.HallOf(0, 1, false, TempleComplex.HasOracle)),
            General(140, 1, 2740), General(141, 1, 2743), General(142, 1, 2742), General(143, 1, 2741), General(144, 1, 2744),
            General(Bazaar, 2, 816, Sector.Food), General(Granary, 4, 2284, Sector.Food),
            General(HuntingLodge, 2, 1050, Sector.Food), General(CattleRanch, 3, 2200, Sector.Food),
            new(Ditch, 1, Ditches.Dry), new(WaterLift, Lifts.Size, Lifts.ImageOf(0), Sector.Food, Site.Bank),
            General(WorkCamp, 2, 2177, Sector.Food), Farm(FigFarm),
            Farm(GrainFarm), Farm(LettuceFarm), Farm(ChickpeaFarm), Farm(PomegranateFarm), Farm(BarleyFarm), Farm(FlaxFarm), Farm(HennaFarm),
            // The tower. The rest of its square are the spaces.
            General(StorageYard, 3, 1352, Sector.Industry),
            OnShore(Dock, 3, Sector.Industry), OnShore(FishingWharf, 2, Sector.Food), OnShore(Shipwright, 3, Sector.Industry),
            OnShore(TransportWharf, 2, Sector.Military), OnShore(WarshipWharf, 3, Sector.Military),
            OnShore(Ferry, FerryLanes.LandingSize, Sector.Infrastructure),
            new(LowBridge, 1, Bridges.ImageOf(1)!.Value, Sector.None, Site.River),
            General(Firehouse, 1, 1234, Sector.Infrastructure), General(Architect, 1, 1247, Sector.Infrastructure),
            General(Police, 1, 1221, Sector.Infrastructure), General(Roadblock, 1, RoadblockImage, Sector.None, Site.Road),
            General(TaxCollector, 2, 1159, Sector.Government), General(Courthouse, 3, 1173, Sector.Government),
            General(FirstPalace, 4, 793, Sector.Government, Site.Groundwater),
            General(188, 5, 800, Sector.Government, Site.Groundwater),
            General(LastPalace, 6, 807, Sector.Government, Site.Groundwater),
            General(FirstMansion, 3, 1120), General(78, 4, 1133), General(LastMansion, 5, 1146),
            General(WoodCutter, 2, 842, Sector.Industry, Site.NearTrees), General(ClayPit, 2, 989, Sector.Industry, Site.NearWater),
            General(ReedGatherer, 2, 2221, Sector.Industry, Site.NearMarsh), General(GoldMine, 2, 926, Sector.Industry, Site.NearOre),
            General(GemMine, 2, 927, Sector.Industry, Site.NearRock), General(CopperMine, 2, 930, Sector.Industry, Site.NearOre),
            General(GraniteQuarry, 2, 925, Sector.Industry, Site.NearRock),
            General(StoneQuarry, 2, 928, Sector.Industry, Site.NearAnyRock), General(LimestoneQuarry, 2, 933, Sector.Industry, Site.NearRock),
            General(SandstoneQuarry, 2, 931, Sector.Industry, Site.NearRock),
            General(Brewery, 2, 1014, Sector.Industry), General(Weaver, 2, 945, Sector.Industry),
            General(Jeweler, 2, 914, Sector.Industry), General(Potter, 2, 958, Sector.Industry),
            General(PapyrusMaker, 2, 978, Sector.Industry), General(Brickworks, 2, 934, Sector.Industry),
            General(CarpentersGuild, 2, 855, Sector.Industry), General(BricklayersGuild, 2, 886, Sector.Industry), General(StonemasonsGuild, 2, 870, Sector.Industry),
            OfExpansion(ArtisansGuild, 2, 726), OfExpansion(LampMaker, 2, 704), OfExpansion(PaintMaker, 2, 715),
            .. MonumentPlan.All.Select(Monumental),
            .. Obelisk.All.Select(obelisk => new BuildingKind(obelisk.Type, obelisk.Size, obelisk.Rough)),
            new BuildingKind(SunTemple.Type, SunTemple.ObeliskSize, SunTemple.Rough),
            new BuildingKind(Sphinx.Type, Sphinx.PieceSize, Sphinx.Rough),
            .. GameData.Mausoleum.All.Select(mausoleum => new BuildingKind(mausoleum.Type, GameData.Mausoleum.PieceSize, mausoleum.Rough)),
            .. RoyalTomb.All.Select(tomb => new BuildingKind(tomb.Type, 2, tomb.Rough)),
            new(GameData.AbuSimbel.Type, 6, GameData.AbuSimbel.Rough),
            .. AlexandrianMonument.All.Select(monument => new BuildingKind(monument.Type, monument.Parts[0].Size, monument.Rough)),
            General(Weaponsmith, 2, 1027, Sector.Military), General(ChariotMaker, 4, 901, Sector.Military),
            General(Academy, 4, 1312, Sector.Military), General(Recruiter, 3, 1319, Sector.Military),
            General(Wall, 1, Walls.Alone.Index), General(Tower, 2, 2338, Sector.Military, Site.ThickWall), General(Gatehouse, GameData.Gatehouse.TowerSize, 2332),
            General(Forts.Infantry, Forts.Size, Forts.Image.Index), General(Forts.Archers, Forts.Size, Forts.Image.Index), General(Forts.Charioteers, Forts.Size, Forts.Image.Index),
        ];

        private static readonly Dictionary<int, BuildingKind> ByType = Kinds.ToDictionary(kind => kind.Type);
        private static readonly Dictionary<GameImage, BuildingKind> ByImage = Kinds.Where(kind => !kind.IsMonument && !IsFarm(kind.Type) && !IsGround(kind.Type) && !TempleComplex.IsUpgrade(kind.Type) && kind.Type is not (Forts.Archers or Forts.Charioteers or Gatehouse)).ToDictionary(kind => kind.Image);

        /// <summary>How a building looks where it is pleasant, for those that change.</summary>
        public static GameImage? FineImageOf(int type) => type switch
        {
            Bazaar      => new("Pharaoh_General", 829),
            WaterSupply => new("Pharaoh_General", 1346),
            _           => null,
        };

        public static IEnumerable<BuildingKind> All => Kinds;

        /// <summary>Null if the type is not one of the square buildings.</summary>
        public static BuildingKind? Find(int type) => ByType.GetValueOrDefault(type);

        // A square building, with nothing in it that depends on the side it faces.
        private static readonly HashSet<int> Turnable = Kinds.Where(kind => !kind.IsMonument && !IsGround(kind.Type) && !Statues.Has(kind.Type) && !Forts.Has(kind.Type)
                && !TempleComplex.Has(kind.Type) && !TempleComplex.IsUpgrade(kind.Type) && !IsFarm(kind.Type)
                && kind.Site is Site.Anywhere or Site.Groundwater or Site.NearTrees or Site.NearWater or Site.NearMarsh or Site.NearOre or Site.NearRock or Site.NearAnyRock
                && kind.Type is not (StorageYard or CattleRanch or Zoo or Gatehouse or Wall or Ditch or Garden or Plaza)).Select(kind => kind.Type).ToHashSet();

        /// <summary>The player may turn it to its other side, which the original does not have: its picture as in a mirror.</summary>
        public static bool CanMirror(int type) => Turnable.Contains(type);

        /// <summary>The building drawn with this image, or null. All the farms have the same images, and all the forts: any of them will do.</summary>
        public static BuildingKind? DrawnWith(GameImage? image) =>
            Floodplain.IsSoil(image) || Floodplain.IsFarmyard(image) ? Find(FigFarm) : Shore.Find(image) is { } onShore ? Find(onShore.Type) : Lifts.Find(image) != null ? Find(WaterLift) : Statues.Find(image) is { } statue ? Find(statue.Type) : image is { } known
                ? ByImage.GetValueOrDefault(known) ?? Kinds.FirstOrDefault(kind => FineImageOf(kind.Type) == known) : null;

        private static BuildingKind Statue(int type, int size) => new(type, size, Statues.FirstOf(type));

        private static BuildingKind OnShore(int type, int size, Sector sector) => new(type, size, Shore.ImageOf(type, 0), sector, Site.Shore);

        private static BuildingKind Farm(int type) =>
            General(type, 3, 2169, type is BarleyFarm or FlaxFarm or HennaFarm ? Sector.Industry : Sector.Food, Site.Farmland);

        private static BuildingKind Monumental(MonumentPlan plan) => new(plan.Type, plan.Columns, plan.Stake) { Rows = plan.Rows };

        private static BuildingKind OfExpansion(int type, int size, int image) => new(type, size, new GameImage("Expansion", image), Sector.Industry);

        private static BuildingKind General(int type, int size, int image, Sector sector = Sector.None, Site site = Site.Anywhere) =>
            new(type, size, new GameImage("Pharaoh_General", image), sector, site);
    }
}
