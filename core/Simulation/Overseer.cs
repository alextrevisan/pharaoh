using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>In the order of their menu and of their tabs.</summary>
    public enum Overseer { Workers, Military, Political, Ratings, Commerce, Granaries, Health, Learning, Diversions, Temples, Treasury, Chief, Monuments }

    /// <summary>Which overseers know more about a building. Its panel offers a way to each one.</summary>
    internal static class OverseersOf
    {
        private const int Wood = BuildingCatalog.Wood, Stone = BuildingCatalog.Stone, Limestone = BuildingCatalog.Limestone, Granite = BuildingCatalog.Granite,
            Sandstone = BuildingCatalog.Sandstone, Bricks = BuildingCatalog.Bricks;
        private const int Deben = 36;

        /// <summary>In their order.</summary>
        public static IReadOnlyList<Overseer> For(CityScene scene, Building building)
        {
            var found = new SortedSet<Overseer>(Subjects(scene, building));
            if (building.IsHouse) return [.. found];
            // The ferries, which the chief answers for, say nothing about it.
            bool isWorkplace = found.Count > 0 || Material(building.Type) != 0 || building.Type is BuildingCatalog.WaterLift or BuildingCatalog.WorkCamp;
            if (isWorkplace && building.Type != BuildingCatalog.Ferry && building.Workers < scene.Models[building.Type].Employees) found.Add(Overseer.Workers);
            return [.. found];
        }

        private static IEnumerable<Overseer> Subjects(CityScene scene, Building building)
        {
            var (city, type) = (scene.City, building.Type);
            if (building.IsHouse)
            {
                yield return Overseer.Granaries;
                if (ForNeed(Evolution.NeedOf(building, scene.Models, city.KindsOfLuxuries)) is { } need) yield return need;
                yield break;
            }
            if (BuildingCatalog.IsFarm(type)) yield return Overseer.Granaries;
            foreach (var each in OfType(type)) yield return each;

            // A request may wait for what is stored there.
            if (type == BuildingCatalog.Granary && Requests(city).Any(item => item is > 0 and <= Building.FoodKinds)
                || type == BuildingCatalog.StorageYard && Requests(city).Any(item => item < Deben)) yield return Overseer.Political;

            if (Material(type) is not 0 and var material && city.Scenario.Monuments.Any(number => Takes(number, material))
                || type == BuildingCatalog.WorkCamp && city.Scenario.Monuments.Any(NeedsPeasants)
                || BuildingCatalog.ResourceOf(type) is not 0 and var product && city.Provisions.Asked.Contains(product)) yield return Overseer.Monuments;
        }

        private static IEnumerable<int> Requests(SavedCity city) => city.Events.All.Where(each => each is { Kind: EventKind.Request, IsActive: true, State: <= EventState.Overdue }).Select(each => each.Item);

        private static Overseer[] OfType(int type) => type switch
        {
            >= 30 and <= 37 or BuildingCatalog.Zoo           => [Overseer.Diversions],
            38 or 39 or >= 41 and <= 43 or 55 or 81 or 82 or 83 or 136 or 138 or 167 or 184 => [Overseer.Chief],
            40 or 44 or 45 or 74 or 94 or 95 or 169 or 171 or 173 or 181 or 182 or 202      => [Overseer.Military],
            46 or 47 or 49 or 92 or 180 or 206               => [Overseer.Health],
            51 or 53                                         => [Overseer.Learning],
            70 or 71 or 76 or 115 or 190 or 194              => [Overseer.Granaries],
            72 or 75 or 109 or 110 or 111 or 113 or 114 or 162 or 192 or 195 => [Overseer.Commerce],
            >= BuildingCatalog.FirstMansion and <= BuildingCatalog.LastMansion => [Overseer.Political],
            86 or 87 or 161 or >= BuildingCatalog.FirstPalace and <= BuildingCatalog.LastPalace => [Overseer.Ratings, Overseer.Treasury],
            112 or 205                                       => [Overseer.Military, Overseer.Commerce],
            203                                              => [Overseer.Commerce, Overseer.Learning],
            >= 177 and <= 179 or 183 or 207 or 208 or 210 or 213 or 222 => [Overseer.Monuments],
            >= BuildingCatalog.FirstTemple and < BuildingCatalog.FirstComplex + BuildingCatalog.Gods or >= BuildingCatalog.FirstShrine and < 150 or 209 => [Overseer.Temples],
            _                                                => [],
        };

        /// <summary>What monuments are made of, by who gets it from the ground.</summary>
        private static int Material(int type) => type switch
        {
            106 => Stone,
            107 => Limestone,
            108 => Wood,
            204 => Bricks,
            216 => Granite,
            221 => Sandstone,
            _   => 0,
        };

        // The original counts the wood of the scaffolds and ramps.
        private static bool Takes(int number, int material) => material switch
        {
            Stone     => number is 1 or 2 or >= 8 and <= 17,
            Limestone => number is >= 1 and <= 7 or >= 13 and <= 17 or 31 or 32,
            Wood      => number is >= 1 and <= 17 or >= 21 and <= 32 or 37,
            Bricks    => number is >= 3 and <= 7 or >= 18 and <= 20,
            Granite   => number is 22 or 23 or 30,
            Sandstone => number is >= 24 and <= 27 or 31 or 32,
            _         => false,
        };

        private static bool NeedsPeasants(int number) => number is > 0 and not (>= 21 and <= 23 or 37);

        /// <summary>Who takes care of what a house lacks.</summary>
        /// <param name="need">The reason, from the first one of those to stay as it is.</param>
        private static Overseer? ForNeed(int need) => need switch
        {
            30 or 62                          => Overseer.Chief,
            31 or 32 or 48 or >= 53 and <= 56 => Overseer.Health,
            >= 33 and <= 38                   => Overseer.Diversions,
            >= 39 and <= 41 or 49 or 57 or 59 or >= 68 => Overseer.Commerce,
            >= 44 and <= 46                   => Overseer.Learning,
            >= 50 and <= 52                   => Overseer.Temples,
            _                                 => null,
        };
    }
}
