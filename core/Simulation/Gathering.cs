using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What grows by itself, and those who cut it.</summary>
    /// <param name="House">The building they work for.</param>
    /// <param name="Load">What each of them brings.</param>
    /// <param name="Growth">The least it grows in a day.</param>
    internal sealed record Crop(int House, int Gatherer, Terrain Ground, int Load, int Growth, int WalkImage, int CutImage, int CarryImage, int CutFrames)
    {
        public static readonly Crop Reeds = new(BuildingCatalog.ReedGatherer, Gathering.ReedCutter, Terrain.Marsh, Load: 50, Growth: 25, 2819, 2915, 3035, CutFrames: 15);
        public static readonly Crop Trees = new(BuildingCatalog.WoodCutter, Gathering.TreeCutter, Terrain.Tree, Load: 25, Growth: 35, 5163, 5267, 5363, CutFrames: 12);
    }

    /// <summary>The reeds of the marshes or the trees of the woods, which grow back slowly, and those who cut them.</summary>
    internal class Gathering(CityScene scene, Walking walking, Crop crop)
    {
        /// <summary>What a cell has when it can be cut.</summary>
        public const byte Grown = 255;
        public const int TreeCutter = FigureType.TreeCutter, ReedCutter = FigureType.ReedCutter;

        private const FigureAction Choosing = (FigureAction)8, Going = (FigureAction)9, Cutting = (FigureAction)10, Carrying = (FigureAction)11;
        private const int ReedTeam = 5, FullHouse = 500;
        private const int ChoosingTime = 10, LongestDelay = 30, CuttingTime = 300;
        private const int ExtraGrowth = 10; // from zero to less than this, at random
        private const int GrowthWithOsiris = 125; // percent, with an oracle
        // The same eight images, for low and for grown reeds. The shores of the marsh always look the same.
        private const string Land = "Pharaoh_Terrain";
        private const int FirstLow = 720, FirstGrown = 800, Images = 8;

        /// <summary>Every image that the reeds and the trees get when they are cut or grow back. A map may start with only some of them.</summary>
        public static IEnumerable<GameImage> PlantImages => new[] { FirstLow, FirstGrown }.SelectMany(first => Enumerable.Range(first, Images)).Select(index => new GameImage(Land, index)).Concat(Woods.Images);

        private readonly SavedCity _city = scene.City;
        private readonly List<(int X, int Y)> _cells = (from y in Enumerable.Range(0, scene.Map.Size) from x in Enumerable.Range(0, scene.Map.Size)
            where scene.Map.IsInside(x, y) && (scene.Map.TerrainAt(x, y) & crop.Ground) != 0 select (x, y)).ToList();

        /// <summary>
        /// A day of growth. As in the original, it starts again if it goes past the end, and only stops there when it
        /// gets to it exactly: on average, after some 250 days.
        /// </summary>
        public void Grow()
        {
            _cells.RemoveAll(at => (scene.Map.TerrainAt(at.X, at.Y) & crop.Ground) == 0); // the land was cleared
            int share = TempleComplexes.IsOf(_city, Gods.Osiris, TempleComplex.HasOracle) ? GrowthWithOsiris : 100;
            foreach (var at in _cells)
                if (_city.Land.GrowthAt(at.X, at.Y) is var growth and < Grown)
                    Set(at, (byte)(growth + (crop.Growth + scene.Random.Next(ExtraGrowth)) * share / 100));
        }

        private void Set((int X, int Y) at, byte growth)
        {
            bool wasGrown = _city.Land.GrowthAt(at.X, at.Y) == Grown, isGrown = growth == Grown;
            _city.Land.SetGrowth(at.X, at.Y, growth);
            if (wasGrown == isGrown) return;
            var cell = scene.Map.CellAt(at.X, at.Y);
            if (ImageFor(at, scene.Map.ImageOf(cell), isGrown) is { } image) scene.SetCell(at, cell with { Image = scene.Map.NumberOf(image) });
        }

        private GameImage? ImageFor((int X, int Y) at, GameImage? now, bool isGrown)
        {
            if (crop.Ground == Terrain.Tree) return Woods.ImageFor(scene.Map, _city.Land.QualityAt(at.X, at.Y), at, isGrown);
            if (now is not { Archive: Land } image
                || image.Index is not (>= FirstLow and < FirstLow + Images or >= FirstGrown and < FirstGrown + Images)) return null;
            return image with { Index = (scene.Map.RandomAt(at.X, at.Y) % Images) + (isGrown ? FirstGrown : FirstLow) };
        }

        /// <summary>More gatherers leave, as long as there is room for what all of them will bring.</summary>
        public void Send(Building house)
        {
            if (house.Type != crop.House) return;
            int staff = house.Workers * 100 / scene.Models[house.Type].Employees;
            int most  = crop.Ground == Terrain.Tree ? staff >= 100 ? 3 : staff >= 50 ? 2 : staff > 0 ? 1 : 0
                : staff >= 100 ? ReedTeam : staff >= 75 ? 4 : staff >= 50 ? 2 : staff > 0 ? 1 : 0;
            int team = Math.Min((FullHouse - house.Goods) / crop.Load, most);
            if (house.Team >= team || Closest(house.Road) == null) return;
            while (house.Team < team && Leave(house)) { }
        }

        private bool Leave(Building house)
        {
            if (walking.Appear(crop.Gatherer, house.Road, Choosing) is not { } figure) return false;
            figure.Building = house.Id;
            figure.Image    = crop.WalkImage;
            figure.Wait     = scene.Random.Next(LongestDelay);
            house.Team++;
            return true;
        }

        public void Move(Figure figure)
        {
            var house = _city.Building(figure.Building);
            if (!house.InUse || house.Type != crop.House)
            {
                _city.FigureStore.Delete(figure);
                return;
            }
            switch (figure.Action)
            {
                case Choosing:
                    if (figure.Wait++ < ChoosingTime) return;
                    if (Closest(figure.At) is { } place && (place == figure.At || walking.Head(figure, place))) figure.Action = Going;
                    else _city.FigureStore.Delete(figure);
                    return;
                case Going:
                    if (walking.Walk(figure)) Walking.Animate(figure, crop.WalkImage);
                    else Start(figure, CanCut(figure.At) ? Cutting : Choosing);
                    return;
                case Cutting:
                    Walking.Animate(figure, crop.CutImage, crop.CutFrames);
                    if (figure.Wait++ < CuttingTime) return;
                    if ((scene.Map.TerrainAt(figure.At.X, figure.At.Y) & crop.Ground) != 0) Set(figure.At, 0);
                    if (walking.Head(figure, house.Road)) figure.Action = Carrying;
                    else _city.FigureStore.Delete(figure);
                    return;
                case Carrying:
                    if (walking.Walk(figure))
                    {
                        Walking.Animate(figure, crop.CarryImage);
                        return;
                    }
                    house.Goods += crop.Load;
                    _city.FigureStore.Delete(figure);
                    return;
            }
        }

        private void Start(Figure figure, FigureAction action)
        {
            _city.FigureStore.ClearRoute(figure);
            (figure.Action, figure.Wait) = (action, 0);
        }

        /// <summary>The closest cell with something to cut, walking from there, or null.</summary>
        private (int X, int Y)? Closest((int X, int Y) from)
        {
            var distances = Paths.DistancesFrom(scene.Map, from, by: Crossing.Ferry);
            var chosen    = Chosen();
            return _cells.Where(at => distances[at.X, at.Y] > 0 && !chosen.Contains(at) && CanCut(at)).OrderBy(at => distances[at.X, at.Y])
                .FirstOrNull();
        }

        /// <summary>
        /// The trees that someone is already on the way to. The original does not have this: there, all of them head for the
        /// closest tree, and those who get there late look for another. The reeds are still cut like that.
        /// </summary>
        private HashSet<(int X, int Y)> Chosen() => crop.Ground != Terrain.Tree ? []
            : _city.Figures().Where(figure => figure.Type == crop.Gatherer && figure.Action == Going).Select(figure => figure.Destination).ToHashSet();

        /// <summary>It is grown and nobody is cutting it.</summary>
        private bool CanCut((int X, int Y) at) => _city.Land.GrowthAt(at.X, at.Y) == Grown && (scene.Map.TerrainAt(at.X, at.Y) & crop.Ground) != 0
            && !_city.FiguresAt(at.X, at.Y).Any(figure => figure.Type == crop.Gatherer && figure.Action == Cutting);
    }
}
