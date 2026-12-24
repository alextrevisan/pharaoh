using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    internal static class HouseModels
    {
        // From this level on, the table already counts the people of the whole house.
        private const int FirstLargeLevel = 10;

        public static int CapacityOf(this BuildingModels models, Building house) =>
            models.House(house.Level).Capacity * (house.Level < FirstLargeLevel ? house.Size * house.Size : 1);
    }

    /// <summary>What the parts of the simulation share: the city, chance and the cells to redraw.</summary>
    internal class CityScene(SavedCity city, BuildingModels models, Random random)
    {
        private readonly HashSet<(int X, int Y)> _touched = new();

        public SavedCity City { get; } = city;
        public CityMap Map { get; } = city.Map;
        public BuildingModels Models { get; } = models;
        public Random Random { get; } = random;

        /// <summary>Deletes the building and its link to the map. The terrain is up to the caller.</summary>
        public void Remove(Building building)
        {
            if (building.IsHouse) City.RemovePeople(building.Population, Random);
            for (int y = building.Y; y < building.Y + building.Size; y++)
                for (int x = building.X; x < building.X + building.Size; x++)
                    if (Map.Contains(x, y) && City.BuildingAt(x, y) == building.Id) City.SetBuildingAt(x, y, 0);
            if (building.Type == BuildingCatalog.Booth) FreeCrossing(building);
            City.RemoveOrders(building);
            if (building.Type == BuildingCatalog.StorageYard)
                foreach (var space in SquareFrom(building).Skip(1).Select(at => City.BuildingAt(at.X, at.Y)).Where(id => id != 0).Select(City.Building).ToArray())
                    if (space.Type == BuildingCatalog.StorageSpace) Remove(space);
            building.Delete();
        }

        /// <summary>The cells of a building, with the spaces of a storage yard.</summary>
        public static (int X, int Y)[] SquareFrom(Building building)
        {
            var (x, y) = (building.X, building.Y);
            int size = building.Type == BuildingCatalog.StorageYard ? BuildingCatalog.Find(building.Type)!.Size : building.Size;
            return Enumerable.Range(0, size * size).Select(i => (x + i % size, y + i / size)).ToArray();
        }

        /// <summary>The closest one by road, or null if none can be reached.</summary>
        public Building? Nearest((int X, int Y) from, IEnumerable<Building> buildings)
        {
            var options = buildings.Where(b => b.HasRoad).ToArray();
            if (options.Length == 0) return null;
            var distances = Paths.DistancesFrom(Map, from, onRoads: true);
            var near = options.Where(b => distances[b.Road.X, b.Road.Y] > 0).ToArray();
            return near.Length == 0 ? null : near.MinBy(b => distances[b.Road.X, b.Road.Y]);
        }

        /// <summary>The roads under a booth are roads again.</summary>
        private void FreeCrossing(Building booth)
        {
            foreach (var at in Construction.SquareOf(booth.X, booth.Y).Where(at => Map.Contains(at.X, at.Y)))
            {
                if (City.BuildingAt(at.X, at.Y) == booth.Id) City.SetBuildingAt(at.X, at.Y, 0);
                var cell = Map.CellAt(at.X, at.Y);
                if ((cell.Terrain & (Terrain.Road | Terrain.Building)) != (Terrain.Road | Terrain.Building)) continue;
                SetCell(at, new CityCell(Map.NumberOf(Construction.RoadFor(Map, at)), CityMap.SingleCell, cell.Terrain & ~Terrain.Building));
            }
        }

        /// <summary>The buildings that have a cell within reach of a square.</summary>
        public IEnumerable<Building> BuildingsAround(int x, int y, int size, int reach)
        {
            var ids = new HashSet<int>();
            for (int row = y - reach; row < y + size + reach; row++)
                for (int column = x - reach; column < x + size + reach; column++)
                    if (Map.Contains(column, row) && City.BuildingAt(column, row) is not 0 and var id) ids.Add(id);
            return ids.Select(City.Building);
        }

        /// <summary>Changes a cell, to be redrawn.</summary>
        public void SetCell((int X, int Y) at, CityCell cell)
        {
            Map.SetCell(at.X, at.Y, cell);
            _touched.Add(at);
        }

        /// <summary>Draws the building with this image.</summary>
        public void Show(Building building, GameImage image)
        {
            for (int y = 0; y < building.Size; y++)
                for (int x = 0; x < building.Size; x++)
                {
                    var at = (X: building.X + x, Y: building.Y + y);
                    SetCell(at, new CityCell(Map.NumberOf(image), CityMap.EdgeOf(x, y, building.Size), Map.TerrainAt(at.X, at.Y)));
                }
        }

        public void ShowHouse(Building house) =>
            Show(house, HouseImages.For(house.Type - Building.FirstHouse, house.Size, Map.RandomAt(house.X, house.Y)));

        /// <summary>The cells changed since the last time.</summary>
        public (int X, int Y)[] TakeTouched()
        {
            if (_touched.Count == 0) return [];
            var cells = _touched.ToArray();
            _touched.Clear();
            return cells;
        }
    }
}
