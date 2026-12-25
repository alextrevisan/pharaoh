using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Reeds of the marshes, which grow back slowly, and the gatherers who cut them.</summary>
    internal class Reeds(CityScene scene, Walking walking)
    {
        public const int Gatherer = 90, Load = 50;

        /// <summary>What a cell of marsh has when it can be cut.</summary>
        public const byte Grown = 255;

        private const FigureAction Choosing = (FigureAction)8, Going = (FigureAction)9, Cutting = (FigureAction)10, Carrying = (FigureAction)11;
        private const int Team = 5, FullHouse = 500;
        private const int ChoosingTime = 10, LongestDelay = 30, CuttingTime = 300;
        private const int GrowthPerDay = 10; // from zero to less than this, at random
        private const int WalkImage = 2819, CutImage = 2915, CarryImage = 3035, CutFrames = 15;
        // The same eight images, for low and for grown reeds. The shores of the marsh always look the same.
        private const int FirstLow = 720, FirstGrown = 800, Images = 8;

        private readonly SavedCity _city = scene.City;
        private readonly (int X, int Y)[] _marsh = (from y in Enumerable.Range(0, scene.Map.Size) from x in Enumerable.Range(0, scene.Map.Size)
            where scene.Map.IsInside(x, y) && (scene.Map.TerrainAt(x, y) & Terrain.Marsh) != 0 select (x, y)).ToArray();

        /// <summary>A day of growth.</summary>
        public void Grow()
        {
            foreach (var at in _marsh)
                if (_city.ReedsAt(at.X, at.Y) is var reeds and < Grown)
                    Set(at, (byte)Math.Min(Grown, reeds + scene.Random.Next(GrowthPerDay)));
        }

        private void Set((int X, int Y) at, byte reeds)
        {
            bool wasGrown = _city.ReedsAt(at.X, at.Y) == Grown, isGrown = reeds == Grown;
            _city.SetReeds(at.X, at.Y, reeds);
            if (wasGrown == isGrown) return;
            var cell = scene.Map.CellAt(at.X, at.Y);
            if (scene.Map.ImageOf(cell) is not { Archive: "Pharaoh_Terrain" } image
                || image.Index is not (>= FirstLow and < FirstLow + Images or >= FirstGrown and < FirstGrown + Images)) return;
            int look = (scene.Map.RandomAt(at.X, at.Y) % Images) + (isGrown ? FirstGrown : FirstLow);
            scene.SetCell(at, cell with { Image = scene.Map.NumberOf(image with { Index = look }) });
        }

        /// <summary>Another gatherer leaves, as long as there is room for what all of them will bring.</summary>
        public void Send(Building house)
        {
            if (house.Type != BuildingCatalog.ReedGatherer || Services.DaysBetween(house.Workers * 100 / scene.Models[house.Type].Employees) is not { } days) return;
            if (++house.DaysSinceWalker <= days) return;
            house.DaysSinceWalker = 0;
            if (house.Team >= Team || house.Goods + (house.Team + 1) * Load > FullHouse || Closest(house.Road) == null) return;
            if (walking.Appear(Gatherer, house.Road, Choosing) is not { } figure) return;
            figure.Building = house.Id;
            figure.Image    = WalkImage;
            figure.Wait     = scene.Random.Next(LongestDelay);
            house.Team++;
        }

        public void Move(Figure figure)
        {
            var house = _city.Building(figure.Building);
            if (!house.InUse || house.Type != BuildingCatalog.ReedGatherer)
            {
                _city.DeleteFigure(figure);
                return;
            }
            switch (figure.Action)
            {
                case Choosing:
                    if (figure.Wait++ < ChoosingTime) return;
                    if (Closest(figure.At) is { } reeds && (reeds == figure.At || walking.Head(figure, reeds))) figure.Action = Going;
                    else Leave(figure, house);
                    return;
                case Going:
                    if (walking.Walk(figure)) Walking.Animate(figure, WalkImage);
                    else Start(figure, CanCut(figure.At) ? Cutting : Choosing);
                    return;
                case Cutting:
                    Walking.Animate(figure, CutImage, CutFrames);
                    if (figure.Wait++ < CuttingTime) return;
                    Set(figure.At, 0);
                    if (walking.Head(figure, house.Road)) figure.Action = Carrying;
                    else Leave(figure, house);
                    return;
                case Carrying:
                    if (walking.Walk(figure))
                    {
                        Walking.Animate(figure, CarryImage);
                        return;
                    }
                    house.Goods += Load;
                    Leave(figure, house);
                    return;
            }
        }

        private void Start(Figure figure, FigureAction action)
        {
            _city.ClearRoute(figure);
            (figure.Action, figure.Wait) = (action, 0);
        }

        private void Leave(Figure figure, Building house)
        {
            house.Team = Math.Max(0, house.Team - 1);
            _city.DeleteFigure(figure);
        }

        /// <summary>The closest cell with reeds to cut, walking from there, or null.</summary>
        private (int X, int Y)? Closest((int X, int Y) from)
        {
            var distances = Paths.DistancesFrom(scene.Map, from, by: Crossing.Ferry);
            return _marsh.Where(at => distances[at.X, at.Y] > 0 && CanCut(at)).Select(at => ((int X, int Y)?)at).MinBy(at => distances[at!.Value.X, at.Value.Y]);
        }

        /// <summary>The reeds are grown and nobody is cutting them.</summary>
        private bool CanCut((int X, int Y) at) => _city.ReedsAt(at.X, at.Y) == Grown
            && !_city.FiguresAt(at.X, at.Y).Any(figure => figure.Type == Gatherer && figure.Action == Cutting);
    }
}
