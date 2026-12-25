using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The yearly flood of the river. The water climbs the floodplain a row of cells at a time, starting from the river,
    /// and leaves in the opposite order. The year is counted in cycles of 25 steps.
    /// </summary>
    internal class Flood(CityScene scene)
    {
        private const int StepsPerCycle = 25;
        private const int DaysPerMonth = SavedCity.DaysPerMonth, StepsPerDay = SavedCity.StepsPerDay;
        private const int CyclesBeforeHarvest = 22, RowsOnTheWayBack = 17;
        private const int PerfectFlood = 100;
        // From the usual flood of the place to that of a year, as seen in the original.
        private static readonly int[] Changes = [-40, -20, 0, 20];
        /// <summary>A harvest leaves this percentage of the fertility.</summary>
        private const int LeftByHarvest = 20;
        private const int Nearby = 4;

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;
        private Dictionary<(int X, int Y), int>? _rows;

        /// <summary>The time to harvest came, some days before the water.</summary>
        public event Action? HarvestTime;

        // How far each cell of the floodplain is from the river.
        private Dictionary<(int X, int Y), int> Rows => _rows ??= FindRows();

        private int StepOfYear => (_city.CurrentMonth * DaysPerMonth + _city.CurrentDay) * StepsPerDay + _city.CurrentStep;
        private const int StepsPerYear = SavedCity.MonthsPerYear * DaysPerMonth * StepsPerDay;
        // A late flood leaves in the first days of the next year, and until then they belong to the year before.
        private int StepOfFlood => StepOfYear < End * StepsPerCycle + StepsPerCycle - StepsPerYear ? StepOfYear + StepsPerYear : StepOfYear;
        private int Start => _city.River(River.Season) * 105 / 100 + 15;
        private int Harvest => Start - CyclesBeforeHarvest;
        private int End => (_city.River(River.Season) + _city.River(River.Duration)) * 105 / 100 + 15 + RowsOnTheWayBack;

        /// <summary>From the harvest until the fields are dry again nothing grows.</summary>
        public bool IsSeason => StepOfFlood / StepsPerCycle is var cycle && cycle >= Harvest && cycle < End;

        /// <summary>The month when the water starts to climb.</summary>
        public int Month => Start * StepsPerCycle / (DaysPerMonth * StepsPerDay);

        /// <summary>The next flood will be better, or worse if negative, than was foretold.</summary>
        public void Improve(int change) =>
            _city.SetRiver(River.NextCopy, Math.Clamp(_city.River(River.NextCopy) + change, 0, PerfectFlood));

        /// <summary>The water takes every farm away with it, if Osiris said so.</summary>
        private void Wash()
        {
            if (_city.MonthsOf(DivineEffect.DeadlyFlood) <= 0) return;
            _city.SetMonthsOf(DivineEffect.DeadlyFlood, 0);
            foreach (var farm in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type) && scene.IsOnFloodplain(b)).ToArray())
            {
                var cells = CityScene.SquareFrom(farm);
                scene.Remove(farm);
                foreach (var at in cells)
                    scene.SetCell(at, new CityCell(_map.NumberOf(Floodplain.Dry(_map, at, 0)), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y) & ~Terrain.Building));
            }
        }

        public void Advance()
        {
            if (Rows.Count == 0 || _city.River(River.Season) == 0) return;
            int now = StepOfFlood, cycle = now / StepsPerCycle, step = now % StepsPerCycle;
            if (step == 0 && cycle == Harvest)
            {
                _city.SetRiver(River.Current, _city.River(River.NextCopy));
                HarvestTime?.Invoke();
            }
            if (step == 0 && cycle == End) Foretell();
            if (step == 0 && cycle == Start) Wash();

            int rising = cycle - Start + 1, falling = End - cycle, highest = _city.River(River.Current) / 10;
            if (rising >= 1 && rising <= highest) Turn(rising, step, Wet);
            // The highest rows go dry first, whatever the depth of this flood.
            if (falling >= 1 && cycle > Start + highest) Turn(falling, step, Dry);
            if (step == 0 && cycle % 2 == 0 && (cycle < Start || cycle >= Start + highest)) Grow();
        }

        /// <summary>
        /// Where the river gets into the ditches of the floodplain: in the rows about the end of the water or, when there is no
        /// flood, in the closest one to the river. From the farthest row: the cell where the
        /// water gets in does not wet the land by itself.
        /// </summary>
        public IEnumerable<(int X, int Y)> Banks()
        {
            int end = Rows.Where(cell => IsWet(cell.Key)).Select(cell => cell.Value).DefaultIfEmpty().Max();
            return Rows.Where(cell => cell.Value >= Math.Max(1, end - 1) && cell.Value <= end + 1)
                .OrderByDescending(cell => cell.Value).Select(cell => cell.Key);
        }

        private void Turn(int row, int step, Action<(int X, int Y)> change)
        {
            foreach (var (at, _) in Rows.Where(cell => cell.Value == row && _map.RandomAt(cell.Key.X, cell.Key.Y) % StepsPerCycle == step)) change(at);
        }

        private bool IsWet((int X, int Y) at) => _map.Contains(at.X, at.Y) && (_map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;

        private void Wet((int X, int Y) at)
        {
            var terrain = _map.TerrainAt(at.X, at.Y);
            if ((terrain & Terrain.Water) != 0) return;
            if ((terrain & Terrain.Road) != 0) terrain = terrain & ~Terrain.Road | Terrain.SunkenRoad;
            terrain &= ~Terrain.Building; // only its number stays while a farm is under water
            _city.SetFertility(at.X, at.Y, Renewed(at));
            scene.SetCell(at, new CityCell(_map.NumberOf(Floodplain.Dry(_map, at, 0)), EdgeOf(at), terrain | Terrain.Water));
            ShowWaterAround(at);
        }

        /// <summary>The mud gives back what the harvest took, as much as the flood is good.</summary>
        private int Renewed((int X, int Y) at)
        {
            int fertility = _city.FertilityAt(at.X, at.Y);
            if (fertility > LeftByHarvest) return fertility;
            // The saved game does not tell how fertile the cell was at first, but the land nobody farms close by does.
            int full = (from y in Enumerable.Range(at.Y - Nearby, 2 * Nearby + 1)
                from x in Enumerable.Range(at.X - Nearby, 2 * Nearby + 1)
                where Rows.ContainsKey((x, y)) && _city.BuildingAt(x, y) == 0
                select _city.FertilityAt(x, y)).Append(fertility * 100 / LeftByHarvest).Max();
            return fertility + (Math.Min(100, full) - fertility) * Math.Min(PerfectFlood, _city.River(River.Current)) / 100;
        }

        private void Dry((int X, int Y) at)
        {
            var terrain = _map.TerrainAt(at.X, at.Y);
            if ((terrain & Terrain.Water) == 0) return;
            bool isRoad = (terrain & Terrain.SunkenRoad) != 0;
            terrain &= ~(Terrain.Water | Terrain.SunkenRoad);
            if (isRoad) terrain |= Terrain.Road;
            if (_city.BuildingAt(at.X, at.Y) != 0) terrain |= Terrain.Building;
            scene.SetCell(at, new CityCell(_map.NumberOf((terrain & Terrain.Ditch) != 0 ? Ditches.For(_map, at, isFull: true) : Floodplain.Dry(_map, at, 0)), EdgeOf(at), terrain));
            if (isRoad) JoinRoads(at);
            ShowWaterAround(at);
            if (_city.BuildingAt(at.X, at.Y) is not (not 0 and var id)) return;
            var farm = _city.Building(id);
            if (Enumerable.Range(0, farm.Size * farm.Size).All(i => !IsWet((farm.X + i % farm.Size, farm.Y + i / farm.Size))))
                scene.Show(farm, Floodplain.Soil(_city.FertilityAt(farm.X, farm.Y)));
        }

        /// <summary>Each cell of a flooded farm is drawn by itself, but remembers its place in it.</summary>
        private byte EdgeOf((int X, int Y) at) => (byte)(CityMap.SingleCell
            | (_city.BuildingAt(at.X, at.Y) is not 0 and var id && _city.Building(id) is var farm ? CityMap.EdgeOf(at.X - farm.X, at.Y - farm.Y, farm.Size) : 0));

        private void JoinRoads((int X, int Y) at)
        {
            foreach (var (x, y) in new[] { at, (at.X, at.Y - 1), (at.X + 1, at.Y), (at.X, at.Y + 1), (at.X - 1, at.Y) })
                if (Rows.ContainsKey((x, y)) && (_map.TerrainAt(x, y) & Terrain.Road) != 0)
                    scene.SetCell((x, y), _map.CellAt(x, y) with { Image = _map.NumberOf(Construction.RoadFor(_map, (x, y))) });
        }

        /// <summary>The shores move with the water.</summary>
        private void ShowWaterAround((int X, int Y) at)
        {
            for (int y = at.Y - 1; y <= at.Y + 1; y++)
                for (int x = at.X - 1; x <= at.X + 1; x++)
                {
                    if (!IsWet((x, y)) || (_map.TerrainAt(x, y) & Terrain.Building) != 0 && !Rows.ContainsKey((x, y))) continue;
                    if (!Rows.ContainsKey((x, y)) && !Floodplain.IsWater(_map.ImageAt(x, y))) continue; // bridges and the like
                    var cell = _map.CellAt(x, y);
                    scene.SetCell((x, y), cell with { Image = _map.NumberOf(Floodplain.Water(_map, (x, y))) });
                }
        }

        /// <summary>Grass covers the mud, a little every other cycle.</summary>
        private void Grow()
        {
            foreach (var at in Rows.Keys)
                if ((_map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Building | Terrain.Road)) == 0
                    && Floodplain.GrowthOf(_map.ImageAt(at.X, at.Y)) is { } growth and < Floodplain.FullGrowth)
                    scene.SetCell(at, _map.CellAt(at.X, at.Y) with { Image = _map.NumberOf(Floodplain.Dry(_map, at, growth + 1)) });
        }

        private void Foretell()
        {
            int next = Math.Clamp(_city.River(River.Usual) + Changes[scene.Random.Next(Changes.Length)], 0, PerfectFlood);
            _city.SetRiver(River.Next, next);
            _city.SetRiver(River.NextCopy, next);
        }

        private Dictionary<(int X, int Y), int> FindRows()
        {
            var rows  = new Dictionary<(int X, int Y), int>();
            var cells = (from y in Enumerable.Range(0, _map.Size)
                from x in Enumerable.Range(0, _map.Size)
                where _map.Contains(x, y)
                select (X: x, Y: y)).ToArray();
            var plain = cells.Where(at => (_map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0).ToHashSet();
            var queue = new Queue<((int X, int Y) At, int Row)>(cells.Where(at => IsWet(at) && !plain.Contains(at)).Select(at => (at, 0)));
            while (queue.TryDequeue(out var from))
                foreach (var side in Paths.Directions)
                {
                    var next = (from.At.X + side.X, from.At.Y + side.Y);
                    if (plain.Contains(next) && rows.TryAdd(next, from.Row + 1)) queue.Enqueue((next, from.Row + 1));
                }
            return rows;
        }
    }
}
