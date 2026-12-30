using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

namespace Pharaoh.Core.Simulation
{
    internal static class HouseModels
    {
        /// <summary>The table counts the people of the whole house, except for four that were merged.</summary>
        public static int CapacityOf(this BuildingModels models, Building house) =>
            models.House(house.Level).Capacity * (house.IsMerged ? house.Size * house.Size : 1);
    }

    /// <summary>What the parts of the simulation share: the city, chance and the cells to redraw.</summary>
    internal class CityScene(SavedCity city, BuildingModels models, Random random)
    {
        private const int MostParts = 525; // of a building

        private readonly HashSet<(int X, int Y)> _touched = new();

        public SavedCity City { get; } = city;
        public CityMap Map { get; } = city.Map;
        public BuildingModels Models { get; set; } = models;
        public Random Random { get; } = random;
        /// <summary>A choice of the player. See <see cref="Storage.Lets"/>.</summary>
        public bool StoresChooseUsers { get; set; }
        /// <summary>How pleasant each cell is, from -100 to 100.</summary>
        public int[,] Pleasantness { get; } = new int[city.Map.Size, city.Map.Size];

        /// <summary>Deletes the building and its link to the map. The terrain is up to the caller.</summary>
        public void Remove(Building building)
        {
            if (Venues.Has(building.Type))
            {
                FreeCrossing(building);
                return;
            }
            if (TempleComplex.Has(building.Type))
            {
                new TempleComplexes(this).Remove(building);
                return;
            }
            if (building.Type is Forts.Fort or Forts.Ground) Disband(building);
            if (building.IsHouse) City.RemovePeople(building.Population, Random);
            foreach (var (x, y) in SquareFrom(building))
                if (Map.Contains(x, y) && City.BuildingAt(x, y) == building.Id) City.SetBuildingAt(x, y, 0);
            if (building.Type == BuildingCatalog.FestivalSquare)
            {
                City.Square = null;
                foreach (var at in SquareFrom(building)) FreeRoad(at);
            }
            City.RemoveOrders(building);
            if (building.Type == BuildingCatalog.StorageYard)
                foreach (var space in SquareFrom(building).Skip(1).Select(at => City.BuildingAt(at.X, at.Y)).Where(id => id != 0).Select(City.Building).ToArray())
                    if (space.Type == BuildingCatalog.StorageSpace) Remove(space);
            building.Delete();
        }

        /// <summary>The fort, its ground and its company go together.</summary>
        private void Disband(Building part)
        {
            var other   = City.Building(part.Type == Forts.Fort ? part.Next : part.Previous);
            var company = City.Company(part.Company);
            (part.Next, part.Previous, part.Company) = (0, 0, 0);
            if (company.IsOurs)
            {
                if (City.Reservists.FirstOrDefault(each => each.Soldier == company.SoldierType && each.Name == company.Name) is { Count: > 0 } veterans) City.Veterans.Add(veterans);
                int id = company.Id;
                foreach (var figure in City.Figures().Where(f => (Army.IsSoldier(f.Type) || f.Type == Army.Standard) && f.Company == id).ToArray()) City.DeleteFigure(figure);
                company.Delete();
                City.CountCompanies();
            }
            if (other.InUse && other.Type is Forts.Fort or Forts.Ground) Remove(other);
        }

        /// <summary>The cells that are lost with the building. The roads under a venue stay.</summary>
        public (int X, int Y)[] GroundOf(Building building) => building.Type == BuildingCatalog.FestivalSquare ? SquareFrom(building).Where(IsNotRoad).ToArray()
            : TempleComplex.Has(building.Type) ? TempleComplexes.CellsOf(new TempleComplexes(this).FirstOf(building))
            : Venues.Has(building.Type)
            ? VenueOf(building).Where(IsNotRoad).ToArray() : SquareFrom(building);

        /// <summary>Nobody else is needed to work there.</summary>
        public bool HasAllStaff(Building building) => building.Workers >= Models[building.Type].Employees;

        public bool IsOnFloodplain(Building building) => Construction.IsOnFloodplain(Map, (building.X, building.Y), building.Size);

        private bool IsNotRoad((int X, int Y) at) => (Map.TerrainAt(at.X, at.Y) & Terrain.Road) == 0;

        /// <summary>The cells of a building, with the spaces of a storage yard and the passage of a gatehouse.</summary>
        public static (int X, int Y)[] SquareFrom(Building building)
        {
            var (x, y) = (building.X, building.Y);
            if (building.Type == BuildingCatalog.Gatehouse) return Gatehouse.CellsOf(isTurned: building.Side == 1).Select(cell => (x + cell.X, y + cell.Y)).ToArray();
            int size = building.Type == BuildingCatalog.StorageYard ? BuildingCatalog.Find(building.Type)!.Size : building.Size;
            return Cells.Square(x, y, size);
        }

        /// <summary>The cells of the map that belong to these parts of a building.</summary>
        public (int X, int Y)[] CellsOf(IEnumerable<Building> parts) =>
            parts.SelectMany(each => SquareFrom(each).Where(at => Map.Contains(at.X, at.Y) && City.BuildingAt(at.X, at.Y) == each.Id)).Distinct().ToArray();

        /// <summary>The same for all the parts of a building whose numbers follow that of the first one.</summary>
        public (int X, int Y)[] CellsOfWhole(Building part) => CellsOf(City.Buildings().Where(b => b.Type == part.Type && b.Id - b.Level == part.Id - part.Level));

        /// <summary>The closest one by road, or null if none can be reached. Those that can be reached may be narrowed down first.</summary>
        public Building? Nearest((int X, int Y) from, IEnumerable<Building> buildings, Func<Building[], Building[]>? narrow = null)
        {
            var options = buildings.Where(b => b.HasRoad).ToArray();
            if (options.Length == 0) return null;
            var distances = Paths.DistancesFrom(Map, from, onRoads: true, Crossing.Ferry);
            var near = options.Where(b => distances[b.Road.X, b.Road.Y] > 0).ToArray();
            if (narrow != null) near = narrow(near);
            return near.Length == 0 ? null : near.MinBy(b => distances[b.Road.X, b.Road.Y]);
        }

        /// <summary>The cells of the whole venue a stage belongs to, which have the numbers of its stages even after they are cleared.</summary>
        private (int X, int Y)[] VenueOf(Building stage)
        {
            var ids = StagesOf(stage).Select(part => part.Id).ToHashSet();
            return (from y in Enumerable.Range(stage.Y - 3, 7)
                from x in Enumerable.Range(stage.X - 3, 7)
                where Map.Contains(x, y) && ids.Contains(City.BuildingAt(x, y))
                select (x, y)).ToArray();
        }

        /// <summary>All the stages of a venue. Each one knows the one before and the one after.</summary>
        public Building[] StagesOf(Building stage)
        {
            var stages = new List<Building> { stage };
            for (int id = stage.Previous; id != 0 && stages.All(s => s.Id != id); id = City.Building(id).Previous) stages.Insert(0, City.Building(id));
            for (int id = stage.Next; id != 0 && stages.All(s => s.Id != id); id = City.Building(id).Next) stages.Add(City.Building(id));
            return stages.Where(s => s.InUse && Venues.Has(s.Type)).ToArray();
        }

        /// <summary>The roads under a venue are roads again, and all its stages are gone.</summary>
        private void FreeCrossing(Building stage)
        {
            var cells  = VenueOf(stage);
            var stages = StagesOf(stage);
            foreach (var part in stages) part.Delete();
            foreach (var at in cells)
            {
                City.SetBuildingAt(at.X, at.Y, 0);
                FreeRoad(at);
            }
        }

        /// <summary>What was built over a road leaves it as it was.</summary>
        private void FreeRoad((int X, int Y) at)
        {
            var cell = Map.CellAt(at.X, at.Y);
            if ((cell.Terrain & (Terrain.Road | Terrain.Building)) != (Terrain.Road | Terrain.Building)) return;
            SetCell(at, new CityCell(Map.NumberOf(Construction.RoadFor(Map, at)), CityMap.SingleCell, cell.Terrain & ~Terrain.Building));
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

        /// <summary>The buildings with cells within reach, and how many. The cells of every part count for the first one.</summary>
        public IEnumerable<(Building Building, int Cells)> CellsAround((int X, int Y) at, int reach)
        {
            var cells = new Dictionary<int, int>();
            for (int y = at.Y - reach; y <= at.Y + reach; y++)
                for (int x = at.X - reach; x <= at.X + reach; x++)
                {
                    if (!Map.Contains(x, y) || City.BuildingAt(x, y) is not (> 0 and var id)) continue;
                    int first = FirstPartOf(id);
                    cells[first] = cells.GetValueOrDefault(first) + 1;
                }
            return cells.Select(pair => (City.Building(pair.Key), pair.Value));
        }

        private int FirstPartOf(int id)
        {
            for (int i = 0; i < MostParts && City.Building(id).Previous is > 0 and var previous; i++) id = previous;
            return id;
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
            Show(house, HouseImages.For(house.Type - Building.FirstHouse, house.IsMerged, Map.RandomAt(house.X, house.Y)));

        /// <summary>Draws again the walls around cells that changed.</summary>
        public void JoinWalls(IEnumerable<(int X, int Y)> cells)
        {
            foreach (var (at, image) in Walls.Outdated(Map, cells).ToArray()) SetCell(at, Map.CellAt(at.X, at.Y) with { Image = Map.NumberOf(image) });
        }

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
