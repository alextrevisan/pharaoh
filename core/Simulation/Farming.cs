using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Farms. Those of the floodplain have no workers of their own: the work camps send peasants, each of which works for
    /// some time, and the whole harvest is made at once, before the flood. Those of the meadows are like any workplace.
    /// </summary>
    internal class Farming(CityScene scene, Walking walking, Flood flood, Industry industry, Monuments monuments)
    {
        public const int Peasant = 85;
        internal const int PeasantImage = 6605;

        internal const FigureAction ToFarm = (FigureAction)10;
        private const int Employees = 10;
        private const int DaysOfWork = 96, FewDays = 48;
        private const int MostOut = 4, FarthestFarm = 40; // of a camp; in cells
        private const int GrowthOfFertility = 16, MostFertile = 99; // the most that a farm grows in a day, and with what
        private const int IrrigatedPlain = 20, IrrigatedMeadow = 40;
        public const int Ripe = 2000;
        private const int BestHarvest = 800;
        private const int LeftByHarvest = 20;
        private const int LocustsTime = 2632, LocustsFeast = 1000; // in steps
        private const int MonthsBeforeFlood = 2;
        private const int LeastExpected = 800, ShareOfHarvest = 8, FitsAnyway = 50, FitsInAGranary = 3200;
        private const int BuildGranary = 202, BuildGranaries = 203; // lines of the warnings

        // The months when each crop is ready out of the floodplain, counted from zero.
        private static readonly Dictionary<int, int[]> Harvests = new()
        {
            [BuildingCatalog.BarleyFarm] = [1, 7], [BuildingCatalog.FlaxFarm] = [11], [BuildingCatalog.GrainFarm] = [0, 4], [BuildingCatalog.LettuceFarm] = [3],
            [BuildingCatalog.PomegranateFarm] = [5, 10], [BuildingCatalog.ChickpeaFarm] = [3], [BuildingCatalog.FigFarm] = [8], [BuildingCatalog.HennaFarm] = [11],
        };

        private readonly SavedCity _city = scene.City;

        /// <summary>The line of a warning.</summary>
        public event Action<int>? Warned;

        private bool _expectsLocusts;
        private int _locusts;

        /// <summary>A day of growth, where someone works.</summary>
        public void Grow()
        {
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)))
            {
                var farm = each;
                if (scene.IsOnFloodplain(farm))
                {
                    if (farm.DaysOfWork == 0 || flood.IsSeason)
                    {
                        farm.Workers = 0;
                        farm.IsWorked = false;
                        farm.DaysOfWork = 0;
                        continue;
                    }
                    farm.DaysOfWork--;
                }
                if (farm.Workers > 0) farm.Progress = Math.Min(Ripe, farm.Progress + GrowthOf(scene, farm));
            }
        }

        /// <summary>How much it grows in a day.</summary>
        internal static int GrowthOf(CityScene scene, Building farm) => GrowthOf(scene, farm, farm.Workers);
        internal static int GrowthOf(CityScene scene, Building farm, int workers) => Math.Max(1, FertilityOf(scene, farm) * GrowthOfFertility * workers / (MostFertile * Employees));

        /// <summary>How fertile the whole land of the farm is, from 1 to 99.</summary>
        public static int FertilityOf(CityScene scene, Building farm)
        {
            var cells     = CellsOf(farm);
            int fertility = cells.Sum(at => scene.City.FertilityAt(at.X, at.Y) + 1) / cells.Length + 1;
            if (farm.IsIrrigated) fertility += scene.IsOnFloodplain(farm) ? IrrigatedPlain : IrrigatedMeadow;
            return Math.Min(MostFertile, fertility);
        }

        /// <summary>The month of the next harvest out of the floodplain. That of this month was in its first day.</summary>
        public static int NextHarvest(int farm, int month) =>
            Harvests[farm].MinBy(harvest => (harvest - month - 1 + SavedCity.MonthsPerYear) % SavedCity.MonthsPerYear);

        /// <summary>How the ground of a farm looks.</summary>
        public GameImage LookOf(Building farm) => scene.IsOnFloodplain(farm)
            ? Floodplain.Soil(CityScene.SquareFrom(farm).Select(at => (int)_city.FertilityAt(at.X, at.Y)).ToArray()) : Floodplain.Farmyard(farm.IsIrrigated);

        private bool IsOnPlain(Building building) => BuildingCatalog.IsFarm(building.Type) && scene.IsOnFloodplain(building);

        private static (int X, int Y)[] CellsOf(Building farm)
        {
            var (x, y, size) = (farm.X, farm.Y, farm.Size);
            return Enumerable.Range(0, size * size).Select(i => (x + i % size, y + i / size)).ToArray();
        }

        /// <summary>Osiris sends locusts, two months before the next flood.</summary>
        public void ExpectLocusts() => _expectsLocusts = true;

        /// <summary>The locusts eat what grows, little by little. The saved game does not have them.</summary>
        public void Suffer()
        {
            if (_expectsLocusts && _city.CurrentMonth == (flood.Month + SavedCity.MonthsPerYear - MonthsBeforeFlood) % SavedCity.MonthsPerYear)
                (_expectsLocusts, _locusts) = (false, LocustsTime);
            if (_locusts == 0) return;
            _locusts--;
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)))
            {
                var farm = each;
                farm.DaysOfWork = 0;
                farm.Progress   = Math.Min(farm.Progress, Math.Max(0, _locusts - LocustsFeast));
            }
        }

        /// <summary>Who works in the farms of the floodplain: someone tills the middle of the field and then sows cell by cell, until it is time to reap.</summary>
        public IEnumerable<Farmhand> Farmhands()
        {
            if (_locusts > 0) yield break;
            foreach (var farm in _city.Buildings().Where(b => IsOnPlain(b) && b.Workers > 0))
            {
                var corner = (X: farm.X, Y: farm.Y + farm.Size - 1); // what chance has for the farm is that of this cell
                var cells  = CellsOf(farm);
                if (cells.Any(at => (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0)) continue;
                int random = scene.Map.RandomAt(corner.X, corner.Y);
                if (farm.Progress < Ripe / TillingShare)
                    yield return new Farmhand(farm.Id, cells[cells.Length / 2], FarmWork.Tilling, (_city.CurrentStep / StepsPerSide + farm.Id) % Paths.Directions.Length);
                else if (flood.IsNear)
                {
                    int today = scene.Map.Contains(corner.X + _city.CurrentDay, corner.Y) ? scene.Map.RandomAt(corner.X + _city.CurrentDay, corner.Y) : random;
                    yield return new Farmhand(farm.Id, cells[today % SidesOfWork], FarmWork.Reaping, random % SidesOfWork);
                }
                else
                {
                    int cell = farm.Progress * cells.Length / (Ripe + 1);
                    yield return new Farmhand(farm.Id, cells[cell], FarmWork.Sowing, (random + cell) % SidesOfWork);
                }
            }
        }
        private const int TillingShare = 5, StepsPerSide = 8, SidesOfWork = 7;

        /// <summary>The farms out of the floodplain harvest when the time of their crop comes, unless the last load is still on the way.</summary>
        public void Reap(Building farm)
        {
            if (!Harvests.TryGetValue(farm.Type, out var months) || _city.CurrentDay != 0 || !months.Contains(_city.CurrentMonth)
                || farm.Walker != 0 || scene.IsOnFloodplain(farm)) return;
            int amount = AmountOf(farm);
            farm.Progress = 0;
            if (amount > 0) Deliver(farm, amount);
        }

        private static int AmountOf(Building farm) => BestHarvest / 100 * (farm.Progress * 100 / Ripe);

        private void Deliver(Building farm, int amount)
        {
            industry.SendLoad(farm, amount);
            if (farm.Type == BuildingCatalog.GrainFarm && _city.Permissions.UsesStraw) industry.SendStraw(farm);
        }

        /// <summary>Tells the player when what the floodplain will give does not fit in the granaries.</summary>
        public void LookForRoom()
        {
            int share = _city.MonthsOf(DivineEffect.DoubleHarvest) > 0 ? 2 : 1;
            int harvest = _city.Buildings().Where(b => IsOnPlain(b) && b.Type is not (BuildingCatalog.BarleyFarm or BuildingCatalog.FlaxFarm or BuildingCatalog.HennaFarm))
                .Sum(farm => ExpectedOf(farm) * share);
            int excess = harvest - _city.Buildings().Where(b => b.Type == BuildingCatalog.Granary).Sum(b => b.GranarySpace);
            if (excess > FitsAnyway) Warned?.Invoke(excess > FitsInAGranary ? BuildGranaries : BuildGranary);
        }

        // People are optimistic: a poor field is counted as a good one.
        private int ExpectedOf(Building farm) => Math.Max(LeastExpected, (GrowthOf(scene, farm, Employees) + farm.Progress * 100 / Ripe) * ShareOfHarvest);

        /// <summary>The farms of the floodplain, just before the water comes.</summary>
        public void Harvest()
        {
            bool isDouble = _city.MonthsOf(DivineEffect.DoubleHarvest) > 0;
            _city.SetMonthsOf(DivineEffect.DoubleHarvest, 0);
            foreach (var each in _city.Buildings().Where(IsOnPlain).ToArray())
            {
                var farm   = each;
                int amount = AmountOf(farm);
                if (isDouble) amount *= 2;
                farm.Progress = 0;
                if (amount == 0) continue;
                if (farm is { HasRoad: true, Walker: 0 }) industry.SendLoad(farm, amount);
                if (farm is { HasRoad: true, Type: BuildingCatalog.GrainFarm } && _city.Permissions.UsesStraw) industry.SendStraw(farm);
                foreach (var at in CellsOf(farm)) _city.SetFertility(at.X, at.Y, Math.Max(1, _city.FertilityAt(at.X, at.Y) * LeftByHarvest / 100));
                scene.Show(farm, LookOf(farm));
            }
        }

        /// <summary>The camp sends a peasant to the closest farm that needs one or, if none does, to the monument.</summary>
        public void Send(Building camp)
        {
            if (camp.Type != BuildingCatalog.WorkCamp) return;
            if (Pace.WorkCamp.DaysFor(camp.Workers * 100 / scene.Models[camp.Type].Employees) is not { } days) return;
            var peasants = _city.Figures().Where(f => f.Type == Peasant).ToArray();
            if (peasants.Count(f => f.Building == camp.Id) >= MostOut || ++camp.DaysSinceWalker <= days) return;
            camp.DaysSinceWalker = 0;
            if (FarmFor(camp, peasants.Select(f => f.Target).ToHashSet()) is not { } farm)
            {
                monuments.SendPeasant(camp);
                return;
            }
            if (walking.Appear(Peasant, camp.Road, ToFarm) is not { } peasant) return;
            peasant.Building = camp.Id;
            peasant.Target   = farm.Id;
            peasant.Image    = PeasantImage;
            if (!walking.Head(peasant, farm.Road, onRoads: true)) _city.DeleteFigure(peasant);
        }

        /// <summary>The closest farm that will soon be without work, and that nobody is going to. Days of work count as cells.</summary>
        private Building? FarmFor(Building camp, HashSet<int> expected)
        {
            if (flood.IsSeason || _locusts > 0) return null;
            var farms = _city.Buildings().Where(b => IsOnPlain(b) && b is { HasRoad: true, DaysOfWork: < FewDays }
                && !expected.Contains(b.Id) && DistanceTo(b) <= FarthestFarm).ToArray();
            if (farms.Length == 0) return null;
            var ways = Paths.DistancesFrom(scene.Map, camp.Road, onRoads: true, Crossing.Ferry);
            return farms.Where(b => ways[b.Road.X, b.Road.Y] > 0).OrderBy(b => DistanceTo(b) + b.DaysOfWork).Select(b => (Building?)b).FirstOrDefault();

            int DistanceTo(Building farm) => Math.Max(Math.Abs(farm.X - camp.Road.X), Math.Abs(farm.Y - camp.Road.Y));
        }

        /// <summary>There is a farm that nobody is going to, out of the flood.</summary>
        private bool DoFarmsWait()
        {
            if (flood.IsSeason) return false;
            var expected = _city.Figures().Where(f => f.Type == Peasant).Select(f => f.Target).ToHashSet();
            return _city.Buildings().Any(b => IsOnPlain(b) && !expected.Contains(b.Id));
        }

        public void Move(Figure peasant)
        {
            if (monuments.Employs(peasant))
            {
                monuments.MovePeasant(peasant, DoFarmsWait);
                return;
            }
            var farm = _city.Building(peasant.Target);
            if (farm.InUse && BuildingCatalog.IsFarm(farm.Type) && peasant.Action == ToFarm && !flood.IsSeason)
            {
                if (walking.Walk(peasant))
                {
                    Walking.Animate(peasant, PeasantImage);
                    return;
                }
                farm.DaysOfWork = DaysOfWork;
                farm.IsWorked   = true;
                farm.Workers    = Employees;
            }
            _city.DeleteFigure(peasant);
        }
    }
}
