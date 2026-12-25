using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Farms of the floodplain. They have no workers of their own: the work camps send peasants, each of which works for
    /// some time. The whole harvest is made at once, before the flood.
    /// </summary>
    internal class Farming(CityScene scene, Walking walking, Flood flood, Industry industry, Monuments monuments)
    {
        public const int Peasant = 85;
        internal const int PeasantImage = 6605;

        private const FigureAction ToFarm = (FigureAction)10;
        private const int Employees = 10;
        private const int DaysOfWork = 96, FewDays = 48;
        private const int ExtraDays = 3; // a full camp sends four peasants a month to a monument
        private const int GrowthOfFertility = 16; // percentage
        public const int Ripe = 2000;
        private const int BestHarvest = 800;
        private const int LeftByHarvest = 20;
        private const int LocustsTime = 2632, LocustsFeast = 1000; // in steps
        private const int MonthsBeforeFlood = 2;

        private readonly SavedCity _city = scene.City;
        private bool _expectsLocusts;
        private int _locusts;

        /// <summary>A day of growth, where someone works.</summary>
        public void Grow()
        {
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)))
            {
                var farm = each;
                if (farm.DaysOfWork == 0 || flood.IsSeason)
                {
                    farm.Workers = 0;
                    farm.IsWorked = false;
                    farm.DaysOfWork = 0;
                    continue;
                }
                farm.DaysOfWork--;
                farm.Progress = Math.Min(Ripe, farm.Progress + (FertilityOf(farm) * GrowthOfFertility + 50) / 100);
            }
        }

        private int FertilityOf(Building farm) => (int)CellsOf(farm).Average(at => _city.FertilityAt(at.X, at.Y));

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

        public void Harvest()
        {
            bool isDouble = _city.MonthsOf(DivineEffect.DoubleHarvest) > 0;
            _city.SetMonthsOf(DivineEffect.DoubleHarvest, 0);
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)).ToArray())
            {
                var farm   = each;
                int amount = BestHarvest / 100 * (farm.Progress * 100 / Ripe);
                if (isDouble) amount *= 2;
                farm.Progress = 0;
                if (amount == 0) continue;
                if (farm is { HasRoad: true, Walker: 0 }) industry.SendLoad(farm, amount);
                if (farm is { HasRoad: true, Type: BuildingCatalog.GrainFarm } && _city.Permissions.UsesStraw) industry.SendStraw(farm);
                foreach (var at in CellsOf(farm)) _city.SetFertility(at.X, at.Y, _city.FertilityAt(at.X, at.Y) * LeftByHarvest / 100);
                scene.Show(farm, Floodplain.Soil(_city.FertilityAt(farm.X, farm.Y)));
            }
        }

        /// <summary>The camp sends a peasant to the closest farm that needs one or, if none does, to the monument.</summary>
        public void Send(Building camp)
        {
            if (camp.Type != BuildingCatalog.WorkCamp) return;
            if (Services.DaysBetween(camp.Workers * 100 / scene.Models[camp.Type].Employees) is not { } days) return;
            if (++camp.DaysSinceWalker <= days) return;
            var expected = _city.Figures().Where(f => f.Type == Peasant).Select(f => f.Target).ToHashSet();
            var waiting  = _city.Buildings().Where(b => !flood.IsSeason && _locusts == 0 && BuildingCatalog.IsFarm(b.Type) && b.DaysOfWork < FewDays && !expected.Contains(b.Id));
            if (scene.Nearest(camp.Road, waiting) is not { } farm)
            {
                if (camp.DaysSinceWalker <= days + ExtraDays) return;
                camp.DaysSinceWalker = 0;
                monuments.SendPeasant(camp);
                return;
            }
            camp.DaysSinceWalker = 0;
            if (walking.Appear(Peasant, camp.Road, ToFarm) is not { } peasant) return;
            peasant.Building = camp.Id;
            peasant.Target   = farm.Id;
            peasant.Image    = PeasantImage;
            if (!walking.Head(peasant, farm.Road, onRoads: true)) _city.DeleteFigure(peasant);
        }

        public void Move(Figure peasant)
        {
            if (monuments.Employs(peasant))
            {
                monuments.MovePeasant(peasant);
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
