using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Images of the land the river floods: from mud to grass, under water, and with crops.</summary>
    internal static class Floodplain
    {
        private const string Archive = "Pharaoh_Terrain", Buildings = "Pharaoh_General";
        private const int FirstDry = 868, Kinds = 8, Stages = 6;
        private const int OpenWater = 1157, WaterKinds = 6, LastWater = 1245;
        private const int FirstSoil = 2169, Soils = 8, FirstFarmyard = 2198;

        // The first image of the plants of each farm.
        private static readonly Dictionary<int, int> Crops = new()
        {
            [BuildingCatalog.BarleyFarm] = 2242, [BuildingCatalog.FigFarm] = 2248, [BuildingCatalog.GrainFarm] = 2254,
            [BuildingCatalog.LettuceFarm] = 2260, [BuildingCatalog.PomegranateFarm] = 2266, [BuildingCatalog.ChickpeaFarm] = 2272,
            [BuildingCatalog.FlaxFarm] = 2278,
            [BuildingCatalog.HennaFarm] = 288,
        };

        public const int FullGrowth = Stages - 1;

        // Bits of the neighbors, clockwise from the north. The odd ones are the corners.
        private const int North = 1, East = 4, South = 16, West = 64;

        // First image by the sides that have water, and how many like it follow.
        private static readonly Dictionary<int, (int First, int Count)> Shores = new()
        {
            [North | East | West] = (1165, 4), [North | East | South] = (1169, 4), [East | South | West] = (1173, 4),
            [North | South | West] = (1177, 4), [North | East] = (1181, 4), [East | South] = (1185, 4), [South | West] = (1189, 4),
            [North | West] = (1193, 4), [East | West] = (1197, 2), [North | South] = (1199, 2), [North] = (1201, 1),
            [East] = (1202, 1), [South] = (1203, 1), [West] = (1204, 1), [0] = (1236, 1),
        };

        // With water on every side, by the corners that do not have it.
        private const int NorthEast = 2, SouthEast = 8, SouthWest = 32, NorthWest = 128;
        private static readonly Dictionary<int, int> Corners = new()
        {
            [SouthWest] = 1207, [NorthWest] = 1208, [NorthEast] = 1209, [SouthEast] = 1210,
            [SouthWest | NorthWest] = 1211, [NorthEast | NorthWest] = 1212, [NorthEast | SouthEast] = 1213, [SouthEast | SouthWest] = 1214,
        };

        private static readonly (int X, int Y)[] Around = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

        /// <summary>From 0, bare mud, to <see cref="FullGrowth"/>. The more fertile the land, the darker it is, and there are two of each.</summary>
        public static GameImage Dry(int fertility, int random, int growth) =>
            new(Archive, FirstDry + Stages * (Math.Clamp(fertility * Kinds / 100, 0, Kinds - 1) & ~1 | random & 1) + growth);

        public static bool IsDry(GameImage? image) => image is { Archive: Archive, Index: >= FirstDry and < FirstDry + Kinds * Stages };

        public static bool IsWater(GameImage? image) => image is { Archive: Archive, Index: >= OpenWater and <= LastWater };

        /// <summary>The water of a cell, with the shores for what is around it. Outside the map counts as water.</summary>
        public static GameImage Water(CityMap map, (int X, int Y) at)
        {
            int wet = 0;
            for (int i = 0; i < Around.Length; i++)
            {
                var (x, y) = (at.X + Around[i].X, at.Y + Around[i].Y);
                if (!map.Contains(x, y) || (map.TerrainAt(x, y) & Terrain.Water) != 0) wet |= 1 << i;
            }
            int random = map.RandomAt(at.X, at.Y), sides = wet & (North | East | South | West), corners = ~wet & 0xaa;
            if (sides != (North | East | South | West)) return new GameImage(Archive, Shores[sides].First + random % Shores[sides].Count);
            // Those with three or more corners are not known.
            return new GameImage(Archive, corners != 0 && Corners.TryGetValue(corners, out int shore) ? shore : OpenWater + random % WaterKinds);
        }

        /// <summary>The ground of a farm, darker the more fertile its cells are on average.</summary>
        public static GameImage Soil(IReadOnlyCollection<int> fertilities) =>
            new(Buildings, FirstSoil + Math.Clamp((fertilities.Sum(fertility => fertility + 1) / fertilities.Count + 1) / FertilityPerSoil, 0, Soils - 1));
        private const int FertilityPerSoil = 14;

        public static bool IsSoil(GameImage? image) => image is { Archive: Buildings, Index: >= FirstSoil and < FirstSoil + Soils };

        /// <summary>A farm out of the floodplain, with its barn at the back. The land that is not irrigated is paler.</summary>
        public static GameImage Farmyard(bool isIrrigated) => new(Buildings, isIrrigated ? FirstFarmyard : FirstFarmyard + 1);

        public static bool IsFarmyard(GameImage? image) => image is { Archive: Buildings, Index: FirstFarmyard or FirstFarmyard + 1 };

        /// <summary>The plants of one cell of a farm, from the first stage to the last.</summary>
        public static GameImage Crop(int farm, int stage) => new(farm == BuildingCatalog.HennaFarm ? "Expansion" : Buildings, Crops[farm] + Math.Clamp(stage, 0, Stages - 1));

        /// <summary>Where the plants of a farm with a barn grow, in the order they do. The rest is the barn.</summary>
        public static readonly (int X, int Y)[] Beds = [(0, 2), (1, 2), (2, 2), (2, 1), (2, 0)];

        /// <summary>How much a farm grows for the plants of one bed to change. Each one fills up before the next one starts.</summary>
        public const int GrowthOfStage = 100;
        private const int StagesOfBed = 4;

        public static GameImage CropInBed(int farm, int grown, int bed)
        {
            int stage = Math.Max(0, grown - bed * StagesOfBed);
            return Crop(farm, stage < StagesOfBed ? stage : Stages - 1);
        }

        /// <summary>In a farm of the floodplain, the plants of a cell are always this many stages behind those of the cell before.</summary>
        public const int StagesBehind = 2;

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(FirstDry, Kinds * Stages).Concat(Enumerable.Range(OpenWater, LastWater - OpenWater + 1)).Select(index => new GameImage(Archive, index))
                .Concat(Enumerable.Range(FirstSoil, Soils).Select(index => new GameImage(Buildings, index))).Concat(Crops.Keys.SelectMany(farm => Enumerable.Range(0, Stages).Select(stage => Crop(farm, stage))));
    }
}
