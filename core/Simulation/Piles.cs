using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;
using static Pharaoh.Core.GameData.BuildingCatalog;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A pile of goods over a building, or the mark of what emptied a house: the image and its place from the corner of the cell that shows the building.</summary>
    /// <param name="MirroredIn">The size of the building if it is seen as in a mirror, or zero.</param>
    public readonly record struct Pile(int Image, int X, int Y, string Archive = "Pharaoh_General", bool IsFromBottom = false, int MirroredIn = 0);

    /// <summary>What a building shows of the goods that it holds.</summary>
    internal static class Piles
    {
        /// <summary>One image for each load, up to the last one. Each has everything that is there.</summary>
        private readonly record struct Stock(int First, int Last, int X, int Y, string Archive = "Pharaoh_General");

        // Over the houses that nobody dares to live in.
        private static readonly Pile Skull = new(1714, 18, -32), Frogs = new(242, 18, -32, "Expansion");

        private const string Expansion = "Expansion";

        // First image of each resource.
        private const int Papyrus = 1526, Beer = 1504, Linen = 1509, Gems = 1514, Weapons = 1498, Wood = 1516, Copper = 1531, Straw = 1496,
            GameMeat = 1491, Reeds = 1521, Clay = 1500, Barley = 1502, Chariots = 1529, Flax = 1507;

        private static readonly Dictionary<int, Stock> Stocks = new()
        {
            [SenetHouse]      = new(Beer, 2, 107, 5),
            [Zoo]             = new(GameMeat, 2, 200, -10),
            [Mortuary]        = new(Linen, 4, 49, 16),
            [ScribalSchool]   = new(Papyrus, 2, 28, 15),
            [Library]         = new(Papyrus, 2, 61, -13),
            [Recruiter]       = new(Weapons, 1, 131, 2),
            [WoodCutter]      = new(Wood, 4, 65, 3),
            [Brewery]         = new(Barley, 2, 43, -1),
            [Weaver]          = new(Flax, 1, 41, 1),
            [Weaponsmith]     = new(Copper, 1, 69, 19),
            [Jeweler]         = new(Gems, 1, 63, -1),
            [Potter]          = new(Clay, 1, 65, 20),
            [HuntingLodge]    = new(GameMeat, 4, 61, 13),
            [CarpentersGuild] = new(Wood, 4, 41, 8),
            [CattleRanch]     = new(Straw, 1, 38, 7),
            [ReedGatherer]    = new(Reeds, 4, 34, 17),
            [PapyrusMaker]    = new(Reeds, 4, 35, 4),
            [Brickworks]      = new(Clay, 1, 52, -17),
            [ChariotMaker]    = new(Wood, 4, 166, -23),
            [ArtisansGuild]   = new(285, 1, 46, 12, Expansion),
            [PaintMaker]      = new(283, 1, 45, 25, Expansion),
            [LampMaker]       = new(281, 1, 15, 8, Expansion),
        };

        // Of the second thing that some need.
        private static readonly Dictionary<int, Stock> OtherStocks = new()
        {
            [Recruiter]  = new(Chariots, 1, 74, 10),
            [Zoo]        = new(Straw, 2, 220, 10),
            [Brickworks] = new(Straw, 1, 91, 2),
            [ArtisansGuild] = new(Clay, 4, 1, 7),
            [LampMaker]  = new(279, 1, 50, 20, Expansion),
        };

        // It depends on the side where the water is.
        private static readonly Stock[] OfShipwright = [new(Wood, 4, 70, 25), new(Wood, 4, 120, -25), new(Wood, 4, 90, 10), new(Wood, 4, 40, -5)];

        private const int FirstFood = 2287, FirstPile = 600, NextPiles = 400;

        // In a granary, in the order in which they fill up. There is no place for more, and the last foods may not show.
        private static readonly (int X, int Y)[] InGranary = [(110, -73), (126, -64), (145, -55), (161, -47), (94, -66), (111, -57), (130, -47), (147, -38)];

        /// <param name="turn">Of the view.</param>
        public static IReadOnlyList<Pile> Of(Building building, int turn = 0)
        {
            if (building.IsHouse) return building.Misfortune switch { Misfortune.Sickness => [Skull], Misfortune.Frogs => [Frogs], _ => [] };
            if (building.Type == Granary)
                return Enumerable.Range(1, Building.FoodKinds).SelectMany(food => Enumerable.Repeat(FirstFood + food - 1, PilesOf(building.GranaryStock(food))))
                    .Zip(InGranary, (image, at) => new Pile(image, at.X, at.Y)).ToArray();

            if (Obelisk.OfType(building.Type) is { } obelisk) return OfScaffold(obelisk.ScaffoldAt(building.Stage));
            if (building.Type == SunTemple.Type) return building.Level > 0 ? [] : OfScaffold(SunTemple.ScaffoldAt(building.PartStage));

            var piles = new List<Pile>();
            if (OtherStocks.TryGetValue(building.Type, out var other)) Add(other, building.OtherGoods);
            if (building.Type == Shipwright) Add(OfShipwright[Turning.Normal(building.Side - turn)], building.Goods);
            else if (Stocks.TryGetValue(building.Type, out var stock)) Add(stock, building.Goods);
            return piles;

            IReadOnlyList<Pile> OfScaffold(IEnumerable<(GameImage Image, int X, int Y)> pieces) =>
                pieces.Select(piece => new Pile(piece.Image.Index, piece.X, piece.Y, piece.Image.Archive)).ToArray();

            void Add(Stock stock, int amount)
            {
                if (amount > 0) piles.Add(new Pile(stock.First + Math.Clamp(amount / Carts.Load - 1, 0, stock.Last), stock.X, stock.Y, stock.Archive));
            }
        }

        private static int PilesOf(int stock) =>
            stock <= 0 ? 0 : Math.Min(InGranary.Length, 1 + (Math.Max(0, stock - FirstPile) + NextPiles - 1) / NextPiles);
    }
}
