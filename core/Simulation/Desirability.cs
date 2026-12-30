using System;
using System.Collections.Generic;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// How pleasant each cell is, from -100 to 100. Every building changes the rings of cells around it, by the values
    /// of the model table.
    /// </summary>
    internal class Desirability(CityScene scene)
    {
        private const int FarthestRing = 6, Limit = 100;
        private const int BesideWater = 10;

        private static readonly DesirabilityModel Rubble = new(-2, 1, 1, 2), Garden = new(3, 1, -1, 3), Plaza = new(4, 1, -2, 2);
        private const int PavedFrom = 5;

        private readonly CityMap _map = scene.Map;
        private readonly int[,] _values = scene.Pleasantness;

        public void Update()
        {
            Measure();
            foreach (var building in scene.City.Buildings()) building.Desirability = Best(building);
            PaveRoads();
        }

        public void Measure()
        {
            Array.Clear(_values);
            for (int y = 0; y < _map.Size; y++)
                for (int x = 0; x < _map.Size; x++)
                {
                    if (!_map.Contains(x, y)) continue;
                    var terrain = _map.TerrainAt(x, y);
                    if ((terrain & Terrain.Rubble) != 0) Spread(x, y, 1, Rubble);
                    if ((terrain & Terrain.Garden) != 0) Spread(x, y, 1, Garden);
                    if ((terrain & Terrain.Road) != 0 && Beautification.IsPlaza(_map.ImageAt(x, y)))
                        Spread(x, y, 1, Plaza);
                }
            foreach (var building in scene.City.Buildings())
                Spread(building.X, building.Y, building.Size, scene.Models[building.Type].Desirability);
        }

        /// <summary>The roads of the pleasant places are paved.</summary>
        private void PaveRoads()
        {
            for (int y = 0; y < _map.Size; y++)
                for (int x = 0; x < _map.Size; x++)
                {
                    if (!_map.Contains(x, y) || !Construction.IsPlainRoad(_map, (x, y))) continue;
                    var image = Construction.RoadFor(_map, (x, y), isPaved: _values[x, y] >= PavedFrom);
                    if (_map.ImageAt(x, y) != image) scene.SetCell((x, y), _map.CellAt(x, y) with { Image = _map.NumberOf(image) });
                }
        }

        private void Spread(int x, int y, int size, DesirabilityModel model)
        {
            foreach (var ((column, row), value) in Rings(x, y, size, model))
                if (_map.Contains(column, row)) _values[column, row] = Math.Clamp(_values[column, row] + value, -Limit, Limit);
        }

        /// <summary>What something of this type changes, with the gardens and the plazas, which are not in the table.</summary>
        public static DesirabilityModel ModelOf(BuildingModels models, int type) => type switch
        {
            BuildingCatalog.Garden => Garden,
            BuildingCatalog.Plaza  => Plaza,
            _                      => models[type].Desirability,
        };

        /// <summary>By how much a square changes each cell around it. Some may be out of the map.</summary>
        public static IEnumerable<((int X, int Y) At, int Value)> Rings(int x, int y, int size, DesirabilityModel model)
        {
            int value = model.Value;
            for (int ring = 1; ring <= Math.Min(model.Range, FarthestRing); ring++)
            {
                for (int row = y - ring; row < y + size + ring; row++)
                {
                    bool edge = row == y - ring || row == y + size + ring - 1;
                    for (int column = x - ring; column < x + size + ring; column += edge ? 1 : size + 2 * ring - 1) yield return ((column, row), value);
                }
                if (ring % Math.Max(1, model.Step) == 0) value += model.Change;
            }
        }

        /// <summary>A building enjoys the best of its cells.</summary>
        private int Best(Building building)
        {
            int best = -Limit;
            for (int y = building.Y; y < building.Y + building.Size; y++)
                for (int x = building.X; x < building.X + building.Size; x++) best = Math.Max(best, _values[x, y]);
            return best + (IsBesideWater(building) ? BesideWater : 0);
        }

        private bool IsBesideWater(Building building)
        {
            for (int i = 0; i < building.Size; i++)
                if (IsWater(building.X + i, building.Y - 1) || IsWater(building.X + i, building.Y + building.Size)
                    || IsWater(building.X - 1, building.Y + i) || IsWater(building.X + building.Size, building.Y + i)) return true;
            return false;
        }

        private bool IsWater(int x, int y) => _map.Contains(x, y) && (_map.TerrainAt(x, y) & Terrain.Water) != 0;
    }
}
