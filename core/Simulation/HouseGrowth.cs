using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The ground houses take as they get larger, and what they leave when they get smaller.</summary>
    internal class HouseGrowth(CityScene scene)
    {
        /// <summary>The first levels that need more ground, up to which houses are plots of a single cell.</summary>
        private const int Residence = 10, Manor = 14, Estate = 18;
        /// <summary>A manor or an estate that goes down keeps the people of one part out of so many.</summary>
        private const int PartsOfManor = 6, PartsOfEstate = 8;

        /// <summary>What stops anything from being there.</summary>
        private const Terrain NotClear = (Terrain)0xeefed77f;

        /// <summary>From the corner of the house to that of the larger ground, in the order they are tried.</summary>
        private static readonly (int X, int Y)[] Corners = [(0, 0), (-1, -1), (-1, 0), (0, -1)];

        private enum Soil { Houses, Clear, Gardens }

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        /// <summary>The side of the ground a level needs. Four small houses may also be merged.</summary>
        public static int SizeOf(int level) => level switch { >= Estate => 4, >= Manor => 3, >= Residence => 2, _ => 1 };

        /// <summary>A new house of a single cell, with nobody. The caller draws it.</summary>
        public Building? Create(int x, int y, int level = 0)
        {
            if (_city.NewBuilding() is not { } house) return null;
            house.Create(Building.FirstHouse + level, x, y, 1, _map);
            house.Level     = level;
            house.HouseSize = 1;
            _city.SetBuildingAt(x, y, house.Id);
            return house;
        }

        /// <summary>
        /// Takes the ground of the next level: that of houses which are not better, then clear land, and gardens only if
        /// there is no other way. False if there is none.
        /// </summary>
        public bool Expand(Building house, int level)
        {
            int size = SizeOf(level);
            if (FindGround(house, size) is not { } corner)
            {
                house.HasNoSpace = true;
                return false;
            }
            var cells = Square(corner, size);
            foreach (var other in HousesIn(cells, house).Where(other => other.Size > 1)) Split(other);
            Absorb(house, HousesIn(cells, house));

            bool hadGardens = cells.Any(IsGarden);
            Occupy(house, corner, size);
            if (hadGardens) DrawGardens();
            return true;
        }

        /// <summary>Makes a single 2x2 house of an inhabited one and three neighbours of the same level.</summary>
        public void Merge(Building house)
        {
            const int size = 2, chance = 5;
            if (house.Size != 1 || (_map.RandomAt(house.X, house.Y) & 7) >= chance) return;
            var others = HousesIn(Square((house.X, house.Y), size), house).Where(other => other.Size == 1 && other.Type == house.Type).ToArray();
            if (others.Length != size * size - 1) return;

            Absorb(house, others);
            Occupy(house, (house.X, house.Y), size);
            house.IsMerged = true;
            house.Room     = Math.Max(0, scene.Models.CapacityOf(house) - house.Population);
            scene.ShowHouse(house);
        }

        /// <summary>
        /// Leaves the ground the level does not need. A residence is again four small houses, and the others
        /// lose most of their people and have gardens around.
        /// </summary>
        public void Shrink(Building house, int level)
        {
            if (house.Level == Residence)
            {
                Split(house);
                return;
            }
            int parts = house.Level == Estate ? PartsOfEstate : PartsOfManor, people = house.Population, size = SizeOf(level);
            var left  = Square((house.X, house.Y), house.Size).Except(Square((house.X, house.Y), size)).ToArray();
            house.Population = Rest(people, parts);
            _city.RemovePeople(people - house.Population, scene.Random);
            for (int slot = 0; slot < Building.StockKinds; slot++) house.SetStock(slot, Rest(house.Stock(slot), parts));

            foreach (var (x, y) in left) _city.SetBuildingAt(x, y, 0);
            Occupy(house, (house.X, house.Y), size);
            foreach (var at in left)
                scene.SetCell(at, new CityCell(_map.NumberOf(Ground.For(_map, at)), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y) & ~Terrain.Building | Terrain.Garden));
            DrawGardens();
        }

        /// <summary>Small houses again, with their part of the people and of what they had.</summary>
        private void Split(Building house)
        {
            var cells = Square((house.X, house.Y), house.Size);
            int level = Math.Min(house.Level, Residence - 1), people = house.Population, share = people / cells.Length;
            var stocks = Enumerable.Range(0, Building.StockKinds).Select(house.Stock).ToArray();

            foreach (var (x, y) in cells) _city.SetBuildingAt(x, y, 0);
            Occupy(house, (house.X, house.Y), 1);
            SetLevel(house, level);
            Fill(house, Rest(people, cells.Length), stock => Rest(stock, cells.Length));
            foreach (var (x, y) in cells.Skip(1))
            {
                if (Create(x, y, level) is { } part) Fill(part, share, stock => stock / cells.Length);
                else _city.RemovePeople(share, scene.Random);
            }

            void Fill(Building part, int count, Func<int, int> shareOf)
            {
                part.EntryDistance = part.Room = 0;
                part.Population    = part.HighestPopulation = count;
                for (int slot = 0; slot < Building.StockKinds; slot++) part.SetStock(slot, shareOf(stocks[slot]));
                scene.ShowHouse(part);
            }
        }

        public static void SetLevel(Building house, int level) => (house.Level, house.Type) = (level, Building.FirstHouse + level);

        /// <summary>What the first of the parts keeps: its own, and what cannot be shared.</summary>
        private static int Rest(int amount, int parts) => amount / parts + amount % parts;

        private void Absorb(Building house, IEnumerable<Building> others)
        {
            foreach (var each in others)
            {
                var other = each;
                house.Population += other.Population;
                for (int slot = 0; slot < Building.StockKinds; slot++) house.SetStock(slot, house.Stock(slot) + other.Stock(slot));
                other.Population = 0; // nobody left the city
                scene.Remove(other);
            }
            house.HighestPopulation = Math.Max(house.HighestPopulation, house.Population);
        }

        private void Occupy(Building house, (int X, int Y) corner, int size)
        {
            house.MoveTo(corner.X, corner.Y, _map);
            house.Size     = house.HouseSize = (byte)size;
            house.IsMerged = false;
            foreach (var (x, y) in Square(corner, size))
            {
                _city.SetBuildingAt(x, y, house.Id);
                scene.SetCell((x, y), _map.CellAt(x, y) with { Terrain = _map.TerrainAt(x, y) & ~Terrain.Garden | Terrain.Building });
            }
        }

        private (int X, int Y)? FindGround(Building house, int size)
        {
            foreach (var soil in Enum.GetValues<Soil>())
                foreach (var (x, y) in Corners)
                    if (Square((house.X + x, house.Y + y), size).All(at => CanTake(house, at, soil))) return (house.X + x, house.Y + y);
            return null;
        }

        private bool CanTake(Building house, (int X, int Y) at, Soil soil)
        {
            if (!_map.Contains(at.X, at.Y)) return false;
            var terrain = _map.TerrainAt(at.X, at.Y);
            if ((terrain & Terrain.Building) != 0)
                return _city.BuildingAt(at.X, at.Y) is not 0 and var id && (id == house.Id || _city.Building(id) is { InUse: true, IsHouse: true } other && other.Level <= house.Level);
            return soil >= Soil.Clear && (terrain & NotClear) == 0 || soil == Soil.Gardens && (terrain & Terrain.Garden) != 0;
        }

        private bool IsGarden((int X, int Y) at) => (_map.TerrainAt(at.X, at.Y) & (Terrain.Garden | Terrain.Building)) == Terrain.Garden;

        private void DrawGardens()
        {
            foreach (var (at, image, edge) in Beautification.DrawGardens(_map).ToArray())
            {
                var cell = new CityCell(_map.NumberOf(image), edge, _map.TerrainAt(at.X, at.Y));
                if (_map.CellAt(at.X, at.Y) != cell) scene.SetCell(at, cell);
            }
        }

        /// <summary>The other houses that have some of the cells.</summary>
        private Building[] HousesIn(IEnumerable<(int X, int Y)> cells, Building house) =>
            cells.Where(at => _map.Contains(at.X, at.Y)).Select(at => _city.BuildingAt(at.X, at.Y)).Where(id => id != 0 && id != house.Id).Distinct()
                .Select(_city.Building).Where(other => other.IsHouse).ToArray();

        private static (int X, int Y)[] Square((int X, int Y) corner, int size) =>
            Enumerable.Range(0, size * size).Select(i => (corner.X + i % size, corner.Y + i / size)).ToArray();
    }
}
