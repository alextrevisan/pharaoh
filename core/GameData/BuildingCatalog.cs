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
    public enum Site { Anywhere, Groundwater, NearWater, NearRock, NearOre, NearTrees, NearMarsh, Crossing, Floodplain }

    /// <summary>A kind of building. The type is its number in saved games, texts and price tables.</summary>
    public sealed record BuildingKind(int Type, int Size, GameImage Image, Sector Sector = Sector.None,
        Site Site = Site.Anywhere)
    {
        public bool NeedsRoad => Sector != Sector.None || Site == Site.Floodplain;
    }

    /// <summary>The square buildings, measured in saved games of the original. Houses are not here.</summary>
    public static class BuildingCatalog
    {
        /// <summary>What a building on fire turns into.</summary>
        public const int BurningRuin = 99;
        public const int HuntingLodge = 115, Granary = 71, Bazaar = 70, Firehouse = 167, Architect = 81, Well = 92,
            WaterSupply = 180, Booth = 31, JugglerSchool = 36, GoldMine = 161, Police = 55, ClayPit = 109,
            Potter = 114, StorageYard = 72, StorageSpace = 73, FigFarm = 196, WorkCamp = 199;

        /// <summary>The first temple and the first shrine. Those of the other gods follow, in the order of the gods.</summary>
        public const int FirstTemple = 60, FirstShrine = 140, Gods = 5;

        private const int FirstPalace = 187, LastPalace = 189;

        public static bool IsFarm(int type) => type == FigFarm;

        // Numbers of the resources.
        private const int Figs = 6, GameMeat = 8, Clay = 11, Pottery = 13, Gold = 21;

        /// <summary>The resource a building makes, or zero.</summary>
        public static int ResourceOf(int type) => type switch
        {
            FigFarm      => Figs,
            HuntingLodge => GameMeat,
            ClayPit      => Clay,
            Potter       => Pottery,
            GoldMine     => Gold,
            _            => 0,
        };

        /// <summary>The resource a workshop needs, or null for the other buildings.</summary>
        public static int? MaterialOf(int type) => type == Potter ? Clay : null;

        public static bool IsPalace(int type) => type is >= FirstPalace and <= LastPalace;

        /// <summary>The god of a temple or shrine, from 0, or null for the other buildings.</summary>
        public static int? GodOf(int type) => type switch
        {
            >= FirstTemple and < FirstTemple + Gods => type - FirstTemple,
            >= FirstShrine and < FirstShrine + Gods => type - FirstShrine,
            _                                       => null,
        };

        private static readonly BuildingKind[] Kinds =
        [
            // The stage of the booth. The rest of its square is over the roads of a crossing.
            General(Booth, 2, 1094, Sector.Entertainment, Site.Crossing),
            General(JugglerSchool, 2, 1071, Sector.Entertainment), General(34, 3, 1070, Sector.Entertainment),
            General(35, 4, 1069, Sector.Entertainment), General(32, 4, 1100, Sector.Entertainment),
            General(41, 1, 2301), General(42, 2, 2305), General(43, 3, 2317),
            General(46, 1, 1260, Sector.Health), General(47, 2, 1286, Sector.Health),
            General(49, 1, 1273, Sector.Health), General(206, 2, 1299, Sector.Health),
            General(WaterSupply, 2, 1344, Sector.Health, Site.Groundwater), General(Well, 1, 1340, Sector.None, Site.Groundwater),
            General(51, 2, 1205, Sector.Education), General(53, 3, 1186, Sector.Education),
            General(60, 3, 2675, Sector.Religion), General(61, 3, 2714, Sector.Religion),
            General(62, 3, 2701, Sector.Religion), General(64, 3, 2727, Sector.Religion),
            General(140, 1, 2740), General(141, 1, 2743), General(142, 1, 2742), General(144, 1, 2744),
            General(Bazaar, 2, 816, Sector.Food), General(Granary, 4, 2284, Sector.Food),
            General(HuntingLodge, 2, 1050, Sector.Food), General(194, 3, 2200, Sector.Food),
            General(WorkCamp, 2, 2177, Sector.Food), General(FigFarm, 3, 2169, Sector.None, Site.Floodplain),
            // The tower. The rest of its square are the spaces.
            General(StorageYard, 3, 1352, Sector.Industry),
            General(Firehouse, 1, 1234, Sector.Infrastructure), General(Architect, 1, 1247, Sector.Infrastructure),
            General(Police, 1, 1221, Sector.Infrastructure),
            General(86, 2, 1159, Sector.Government), General(184, 3, 1173, Sector.Government),
            General(FirstPalace, 4, 793, Sector.Government, Site.Groundwater),
            General(LastPalace, 6, 807, Sector.Government, Site.Groundwater), General(79, 5, 1146),
            General(108, 2, 842, Sector.Industry, Site.NearTrees), General(ClayPit, 2, 989, Sector.Industry, Site.NearWater),
            General(195, 2, 2221, Sector.Industry, Site.NearMarsh), General(GoldMine, 2, 926, Sector.Industry, Site.NearOre),
            General(162, 2, 927, Sector.Industry, Site.NearRock), General(217, 2, 930, Sector.Industry, Site.NearRock),
            General(216, 2, 925, Sector.Industry, Site.NearRock),
            General(110, 2, 1014, Sector.Industry), General(111, 2, 945, Sector.Industry),
            General(113, 2, 914, Sector.Industry), General(Potter, 2, 958, Sector.Industry),
            General(203, 2, 978, Sector.Industry), General(204, 2, 934, Sector.Industry),
            General(177, 2, 855, Sector.Industry), General(179, 2, 870, Sector.Industry),
            General(112, 2, 1027, Sector.Military), General(205, 4, 901, Sector.Military),
            General(94, 4, 1312, Sector.Military), General(95, 3, 1319, Sector.Military),
        ];

        private static readonly Dictionary<int, BuildingKind> ByType = Kinds.ToDictionary(kind => kind.Type);
        private static readonly Dictionary<GameImage, BuildingKind> ByImage = Kinds.ToDictionary(kind => kind.Image);

        public static IEnumerable<BuildingKind> All => Kinds;

        /// <summary>Null if the type is not one of the square buildings.</summary>
        public static BuildingKind? Find(int type) => ByType.GetValueOrDefault(type);

        /// <summary>The building drawn with this image, or null.</summary>
        public static BuildingKind? DrawnWith(GameImage? image) =>
            Floodplain.IsSoil(image) ? Find(FigFarm) : image is { } known ? ByImage.GetValueOrDefault(known) : null;

        private static BuildingKind General(int type, int size, int image, Sector sector = Sector.None, Site site = Site.Anywhere) =>
            new(type, size, new GameImage("Pharaoh_General", image), sector, site);
    }
}
