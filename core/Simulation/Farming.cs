using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Farms of the floodplain. They have no workers of their own: the work camps send peasants, each of which works for
    /// some time. The whole harvest is made at once, before the flood.
    /// </summary>
    internal class Farming(CityScene scene, Walking walking, Flood flood, Industry industry)
    {
        public const int Peasant = 85;

        private const FigureAction ToFarm = (FigureAction)10;
        private const int PeasantImage = 6605;
        private const int Employees = 10;
        private const int DaysOfWork = 96, FewDays = 48;
        private const int GrowthOfFertility = 16; // percentage
        public const int Ripe = 2000;
        private const int BestHarvest = 800;
        private const int LeftByHarvest = 20;

        private readonly SavedCity _city = scene.City;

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

        public void Harvest()
        {
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type)).ToArray())
            {
                var farm   = each;
                int amount = BestHarvest / 100 * (farm.Progress * 100 / Ripe);
                farm.Progress = 0;
                if (amount == 0) continue;
                if (farm is { HasRoad: true, Walker: 0 }) industry.SendLoad(farm, amount);
                foreach (var at in CellsOf(farm)) _city.SetFertility(at.X, at.Y, _city.FertilityAt(at.X, at.Y) * LeftByHarvest / 100);
                scene.Show(farm, Floodplain.Soil(_city.FertilityAt(farm.X, farm.Y)));
            }
        }

        /// <summary>The camp sends a peasant to the closest farm that needs one.</summary>
        public void Send(Building camp)
        {
            if (camp.Type != BuildingCatalog.WorkCamp || flood.IsSeason) return;
            if (Services.DaysBetween(camp.Workers * 100 / scene.Models[camp.Type].Employees) is not { } days) return;
            if (++camp.DaysSinceWalker <= days) return;
            camp.DaysSinceWalker = 0;
            var expected = _city.Figures().Where(f => f.Type == Peasant).Select(f => f.Target).ToHashSet();
            if (scene.Nearest(camp.Road, _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type) && b.DaysOfWork < FewDays && !expected.Contains(b.Id))) is not { } farm
                || walking.Appear(Peasant, camp.Road, ToFarm) is not { } peasant) return;
            peasant.Building = camp.Id;
            peasant.Target   = farm.Id;
            peasant.Image    = PeasantImage;
            if (!walking.Head(peasant, farm.Road, onRoads: true)) _city.DeleteFigure(peasant);
        }

        public void Move(Figure peasant)
        {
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
