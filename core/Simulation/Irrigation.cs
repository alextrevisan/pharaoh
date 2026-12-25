using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The water in the ditches, found again every day. It comes from the lifts and from the river over the floodplain, and
    /// makes the land close to it more fertile.
    /// </summary>
    internal class Irrigation(CityScene scene, Flood flood, Farming farming)
    {
        private const int Reach = 2;
        private static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        public void Flow()
        {
            var watered = new HashSet<(int X, int Y)>();
            var full    = new HashSet<(int X, int Y)>();
            var lifts   = _city.Buildings().Where(b => b.Type == BuildingCatalog.WaterLift).ToArray();
            foreach (var each in lifts)
            {
                var lift  = each;
                lift.Lift = Lifts.Mouth(lift.X, lift.Y, lift.Side).Any(IsWater) ? LiftState.Ready : LiftState.Dry;
            }
            foreach (var at in flood.Banks().Where(at => Ditches.Has(_map, at))) Fill(at);

            // The water of a lift may get to others.
            while (lifts.Where(b => b.Lift == LiftState.Ready && b.Workers > 0).ToArray() is { Length: > 0 } ready)
                foreach (var each in ready)
                {
                    var lift  = each;
                    lift.Lift = LiftState.Working;
                    foreach (var at in Lifts.Mouth(lift.X, lift.Y, lift.Side ^ 2)) Fill(at);
                }
            foreach (var lift in lifts)
            {
                if (lift.Lift != LiftState.Dry && lift.Workers > 0) Water(lift.X, lift.Y, Lifts.Size);
                var image = Lifts.ImageOf(lift.Side, Lifts.IsByPlain(_map, lift.X, lift.Y), lift.Lift != LiftState.Dry);
                if (_map.ImageAt(lift.X, lift.Y) != image) scene.Show(lift, image);
            }
            Show(watered, full);
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)))
            {
                var farm = each;
                bool isIrrigated = CityScene.SquareFrom(farm).Any(watered.Contains);
                if (farm.IsIrrigated == isIrrigated) continue;
                farm.IsIrrigated = isIrrigated;
                if (!scene.IsOnFloodplain(farm)) scene.Show(farm, farming.LookOf(farm));
            }

            void Fill((int X, int Y) start)
            {
                if (!Ditches.Has(_map, start) || IsWater(start) || !full.Add(start)) return;
                var queue = new Queue<(int X, int Y)>([start]);
                while (queue.TryDequeue(out var at))
                    foreach (var side in Sides)
                    {
                        var next = (X: at.X + side.X, Y: at.Y + side.Y);
                        if (!_map.Contains(next.X, next.Y)) continue;
                        if (_city.BuildingAt(next.X, next.Y) is not 0 and var id && _city.Building(id) is { Type: BuildingCatalog.WaterLift, Lift: LiftState.Dry } lift) lift.Lift = LiftState.Ready;
                        if (!Ditches.Has(_map, next) || IsWater(next) || !full.Add(next)) continue;
                        Water(next.X, next.Y, 1);
                        queue.Enqueue(next);
                    }
            }

            void Water(int x, int y, int size)
            {
                for (int row = y - Reach; row < y + size + Reach; row++)
                    for (int column = x - Reach; column < x + size + Reach; column++)
                        if (_map.Contains(column, row)) watered.Add((column, row));
            }
        }

        // The reach of the water cannot be seen, so nothing has to be drawn again for it.
        private void Show(HashSet<(int X, int Y)> watered, HashSet<(int X, int Y)> full)
        {
            for (int y = 0; y < _map.Size; y++)
                for (int x = 0; x < _map.Size; x++)
                {
                    if (!_map.Contains(x, y)) continue;
                    var cell    = _map.CellAt(x, y);
                    var terrain = watered.Contains((x, y)) ? cell.Terrain | Terrain.Watered : cell.Terrain & ~Terrain.Watered;
                    if (terrain != cell.Terrain) _map.SetCell(x, y, cell = cell with { Terrain = terrain });
                    if (!Ditches.IsSeen(_map, (x, y))) continue;
                    var image = _map.NumberOf(Ditches.For(_map, (x, y), full.Contains((x, y)), Ditches.IsPaved(_map.ImageAt(x, y))));
                    if (image != cell.Image) scene.SetCell((x, y), cell with { Image = image });
                }
        }

        private bool IsWater((int X, int Y) at) => _map.Contains(at.X, at.Y) && (_map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;
    }
}
