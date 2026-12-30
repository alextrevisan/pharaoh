using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The yearly flood of the river. The water climbs the floodplain a row of cells at a time, starting from the river,
    /// and leaves in the opposite order. The year is counted in cycles of 25 steps.
    /// </summary>
    internal class Flood(CityScene scene)
    {
        private const int StepsPerCycle = 25;
        private const int DaysPerMonth = CityClock.DaysPerMonth, StepsPerDay = CityClock.StepsPerDay;
        private const int CyclesBeforeHarvest = 22, CyclesOfWarning = 49, MostRows = 30;
        private const int PerfectFlood = 100, MostFertile = 99;
        // What a year may bring over the usual flood of the place, and how often in 100 years.
        private static readonly (int Often, int Change)[] Chances =
            [(2, 100), (3, 80), (5, 60), (10, 40), (15, 20), (30, 0), (15, -20), (10, -40), (5, -60), (3, -80), (2, -100)];
        private const int Rolls = 99, DailyStep = 5, GiftOfOsiris = 10;
        private const int MonthOfForecast = 8, ForecastStep = 20;
        // By how good it looks. The first two that are not the worst also ask to please Osiris, where people worship him.
        private static readonly int[] Forecasts = [344, 343, 342, 347, 348, 349], ForecastsWithOsiris = [344, 345, 346, 347, 348, 349];

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;
        private Dictionary<(int X, int Y), int>? _rows;
        private int? _highest;
        private readonly int[] _growth = new int[MostRows + 1]; // of the grass, by row
        private int _turn = -1;
        private ILookup<int, (int X, int Y)>? _cells;

        /// <summary>What the priests expect of the next flood, once a year: the number of their message.</summary>
        public event Action<int>? Foretold;

        /// <summary>The time to harvest came, some days before the water.</summary>
        public event Action? HarvestTime;

        /// <summary>It is time to look for room for the harvest, long before the water.</summary>
        public event Action? HarvestNears;

        // How far each cell of the floodplain is from the river.
        private Dictionary<(int X, int Y), int> Rows => _rows ??= FindRows();

        private ILookup<int, (int X, int Y)> Cells => _cells ??= Rows.ToLookup(cell => cell.Value, cell => cell.Key);

        // The last row there is.
        private int Highest => _highest ??= Math.Min(MostRows, Rows.Values.DefaultIfEmpty().Max());

        private int StepOfYear => (_city.CurrentMonth * DaysPerMonth + _city.CurrentDay) * StepsPerDay + _city.CurrentStep;
        private const int StepsPerYear = CityClock.MonthsPerYear * DaysPerMonth * StepsPerDay;
        // A late flood leaves in the first days of the next year, and until then they belong to the year before.
        private int StepOfFlood => StepOfYear < End * StepsPerCycle + StepsPerCycle - StepsPerYear ? StepOfYear + StepsPerYear : StepOfYear;
        private int Start => _city.Land.River(River.Season) * 105 / 100 + 15;
        private int Harvest => Start - CyclesBeforeHarvest;
        private int End => Start + _city.Land.River(River.Duration) + 2 * Highest;

        /// <summary>From the harvest until the fields are dry again nothing grows.</summary>
        public bool IsSeason => StepOfFlood / StepsPerCycle is var cycle && cycle >= Harvest && cycle < End;

        /// <summary>The water is about to come, and people reap what there is.</summary>
        public bool IsNear => Start - StepOfFlood / StepsPerCycle is > 0 and < CyclesOfReaping;
        private const int CyclesOfReaping = 28;

        /// <summary>The water is near, rising or high: until it starts to leave, nobody goes back to a farm of the floodplain.</summary>
        public bool KeepsPeopleAway => _city.Land.River(River.Season) != 0 && StepOfFlood / StepsPerCycle is var cycle
            && cycle > Start - CyclesOfReaping && cycle < End - Highest * _city.Land.River(River.Current) / PerfectFlood;

        /// <summary>The month when the water starts to climb.</summary>
        public int Month => Start * StepsPerCycle / (DaysPerMonth * StepsPerDay);

        /// <summary>The month that farmers expect it in.</summary>
        internal static int MonthIn(SavedCity city) => city.Land.River(River.Season) / 30;

        /// <summary>The next flood will be better, or worse if negative, than was foretold.</summary>
        public void Improve(int change) =>
            _city.Land.SetRiver(River.NextCopy, Math.Clamp(_city.Land.River(River.NextCopy) + change, 0, PerfectFlood));

        /// <summary>The water takes every farm away with it, if Osiris said so.</summary>
        private void Wash()
        {
            if (_city.Gods.MonthsOf(DivineEffect.DeadlyFlood) <= 0) return;
            _city.Gods.SetMonthsOf(DivineEffect.DeadlyFlood, 0);
            foreach (var farm in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type) && scene.IsOnFloodplain(b)).ToArray())
            {
                var cells = farm.Cells();
                scene.Remove(farm);
                foreach (var at in cells)
                    scene.SetCell(at, new CityCell(_map.NumberOf(LandAt(at)), CityMap.SingleCell, _map.TerrainAt(at.X, at.Y) & ~Terrain.Building));
            }
        }

        public void Advance()
        {
            if (Rows.Count == 0 || _city.Land.River(River.Season) == 0) return;
            int now = StepOfFlood, cycle = now / StepsPerCycle, step = now % StepsPerCycle;
            if (step == 0 && cycle == Start - CyclesOfWarning) HarvestNears?.Invoke();
            if (step == 0 && cycle == Harvest) HarvestTime?.Invoke();
            if (step == 0 && cycle == Start - 1) Settle();
            if (step == 0 && cycle == Start) Wash();

            int rising = cycle - Start + 1, falling = End - cycle, highest = Highest * _city.Land.River(River.Current) / PerfectFlood;
            if (_city.CurrentStep == 1 && !(rising >= 1 && rising <= highest)) ComeCloser();
            if (now % StepsPerYear == MonthOfForecast * DaysPerMonth * StepsPerDay) Foretold?.Invoke(Forecast);
            if (rising >= 1 && rising <= highest) Turn(rising, step, Wet);
            // The highest rows go dry first, whatever the depth of this flood.
            if (falling >= 1 && cycle > Start + highest) Turn(falling, step, Dry);
            if (step == 0 && cycle == Start + Highest) Array.Clear(_growth);
            Grow();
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
            terrain &= ~(Terrain.Building | Terrain.Rubble); // only the number of a farm stays while it is under water
            _city.Land.SetFertility(at.X, at.Y, FertilityOf(Rows[at]));
            scene.SetCell(at, new CityCell(_map.NumberOf(LandAt(at)), EdgeOf(at), terrain | Terrain.Water));
            ShowWaterAround(at);
        }

        /// <summary>The mud makes the land as fertile as it can be, the most beside the river, whatever the harvests took from it.</summary>
        private static int FertilityOf(int row) => Math.Max(1, MostRows + 1 - row) * MostFertile / MostRows;

        private void Dry((int X, int Y) at)
        {
            var terrain = _map.TerrainAt(at.X, at.Y);
            if ((terrain & Terrain.Water) == 0) return;
            bool isRoad = (terrain & Terrain.SunkenRoad) != 0;
            terrain &= ~(Terrain.Water | Terrain.SunkenRoad);
            if (isRoad) terrain |= Terrain.Road;
            if (_city.BuildingAt(at.X, at.Y) != 0) terrain |= Terrain.Building;
            scene.SetCell(at, new CityCell(_map.NumberOf((terrain & Terrain.Ditch) != 0 ? Ditches.For(_map, at, isFull: true) : LandAt(at)), EdgeOf(at), terrain));
            if (isRoad) JoinRoads(at);
            ShowWaterAround(at);
            if (_city.BuildingAt(at.X, at.Y) is not (not 0 and var id)) return;
            var farm = _city.Building(id);
            if (Enumerable.Range(0, farm.Size * farm.Size).All(i => !IsWet((farm.X + i % farm.Size, farm.Y + i / farm.Size))))
                scene.Show(farm, Floodplain.Soil(farm.Cells().Select(cell => (int)_city.Land.FertilityAt(cell.X, cell.Y)).ToArray()));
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

        /// <summary>
        /// Grass covers the mud since the water starts to leave, one row at a time, until some time after it left. From then
        /// to the next flood nothing changes. The saved game does not tell how far it went.
        /// </summary>
        private void Grow()
        {
            // Halfway to the next flood, the last one is over.
            double cycles = StepsPerYear / (double)StepsPerCycle;
            int now = StepOfYear, cycle = now / StepsPerCycle, fraction = now * TurnsPerCycle / StepsPerCycle % TurnsPerCycle;
            int sinceEnd = cycle - End + (Start - cycle > cycles / 2 ? (int)cycles : 0);
            int turn = (sinceEnd + Highest) * TurnsPerCycle + fraction;
            if (turn < 0 || turn >= TurnsOfRow * Highest || turn == _turn) return;
            _turn = turn;
            // While the water leaves, only the rows behind it.
            int row = turn % Highest + Math.Max(0, -1 - sinceEnd);
            if (row < 1 || row >= _growth.Length || _growth[row] >= Floodplain.FullGrowth) return;
            _growth[row]++;
            foreach (var at in Cells[row]) ShowLand(at);
        }
        private const int TurnsPerCycle = 6, TurnsOfRow = 60;

        /// <summary>The city was opened, and the land is bare again, as in the original game.</summary>
        public void Reopen()
        {
            foreach (var at in Rows.Keys) ShowLand(at);
        }

        private void ShowLand((int X, int Y) at)
        {
            if ((_map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Building | Terrain.Road | Terrain.Ditch)) == 0 && Floodplain.IsDry(_map.ImageAt(at.X, at.Y)))
                scene.SetCell(at, _map.CellAt(at.X, at.Y) with { Image = _map.NumberOf(LandAt(at)) });
        }

        /// <summary>The land of the floodplain with nothing on it.</summary>
        public GameImage LandAt((int X, int Y) at) =>
            Floodplain.Dry(_city.Land.FertilityAt(at.X, at.Y), _map.RandomAt(at.X, at.Y), Rows.TryGetValue(at, out int row) && row < _growth.Length ? _growth[row] : 0);

        // What is expected of this flood is what it will be. Whoever has a complex of Osiris gets some more.
        private int Expected => Math.Min(PerfectFlood, _city.Land.River(River.Next) + (HasComplexOfOsiris ? GiftOfOsiris : 0));
        private bool HasComplexOfOsiris => _city.Buildings().Any(b => b.Type == BuildingCatalog.FirstComplex + Gods.Osiris);
        private int Forecast => (_city.Permissions.RoleOf(Gods.Osiris) != 0 ? ForecastsWithOsiris : Forecasts)[Quality];
        /// <summary>How good the next flood should be, from 0, none at all, to 5.</summary>
        public int Quality => (Expected + ForecastStep - 1) / ForecastStep;
        /// <summary>When it should come, in halves of a month since the year began. The season is in days of months of 30.</summary>
        public int HalfMonth => _city.Land.River(River.Season) / 15;

        /// <summary>What people expect gets closer to what will come, little by little.</summary>
        private void ComeCloser()
        {
            int expected = _city.Land.River(River.Next), coming = _city.Land.River(River.NextCopy);
            if (expected != coming) _city.Land.SetRiver(River.Next, expected + Math.Clamp(coming - expected, -DailyStep, DailyStep));
        }

        /// <summary>The water is about to climb: this flood is settled, and the one of the next year is drawn.</summary>
        private void Settle()
        {
            _city.Land.SetRiver(River.Current, Expected);
            _city.Land.SetRiver(River.NextCopy, Math.Clamp(_city.Land.River(River.Usual) + ChangeOf(scene.Random.Next(Rolls) + 1), 0, PerfectFlood));
        }

        internal static int ChangeOf(int roll)
        {
            int which = 0;
            for (int sum = Chances[0].Often; roll >= sum; sum += Chances[which].Often) which++;
            return Chances[which].Change;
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
