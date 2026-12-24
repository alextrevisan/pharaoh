using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Those who leave their building to wander the streets and serve the houses they pass: water carriers, fire
    /// marshals and architects.
    /// </summary>
    internal class Services(CityScene scene, Walking walking)
    {
        private const int Reach = 2, WellReach = 2;
        private const int FullService = 96;

        /// <summary>Someone who patrols from a kind of building. The actions and images are those of the original.</summary>
        private sealed record Round(int Building, int Figure, FigureAction Roaming, int Image, int Length, Action<Building> Serve)
        {
            public FigureAction Returning => Roaming + 1;
        }

        private static readonly Round[] Rounds =
        [
            new(BuildingCatalog.WaterSupply, 87, FigureAction.Roaming, 4379, 384, house => house.Water = FullService),
            new(BuildingCatalog.Firehouse, 10, FigureAction.RoamingOnDuty, 955, 640, building => building.FireRisk = 0),
            new(BuildingCatalog.Architect, 8, FigureAction.RoamingOnDuty, 851, 640, building => building.DamageRisk = 0),
        ];
        private static readonly Dictionary<int, Round> ByBuilding = Rounds.ToDictionary(round => round.Building);
        private static readonly Dictionary<int, Round> ByFigure = Rounds.ToDictionary(round => round.Figure);

        private readonly SavedCity _city = scene.City;

        public static bool Has(int figure) => ByFigure.ContainsKey(figure);

        /// <summary>Days between one walker and the next, by the percentage of workers. Null if nobody leaves.</summary>
        public static int? DaysBetween(int staff) => staff switch
        {
            >= 100 => 0,
            >= 75  => 1,
            >= 50  => 3,
            >= 25  => 7,
            > 0    => 15,
            _      => null,
        };

        public void Send(Building building)
        {
            if (!ByBuilding.TryGetValue(building.Type, out var round) || building.Walker != 0) return;
            int needed = scene.Models[building.Type].Employees;
            if (needed == 0 || DaysBetween(building.Workers * 100 / needed) is not { } days) return;
            if (++building.DaysSinceWalker <= days) return;
            building.DaysSinceWalker = 0;
            if (walking.Appear(round.Figure, building.Road, round.Roaming) is not { } figure) return;
            building.Walker = figure.Id;
            figure.Image    = round.Image;
            walking.StartRoaming(figure, building, round.Length);
        }

        public void Move(Figure figure)
        {
            var round    = ByFigure[figure.Type];
            var building = _city.Building(figure.Building);
            if (!building.InUse || building.Walker != figure.Id)
            {
                _city.DeleteFigure(figure);
                return;
            }
            if (figure.Action != round.Roaming && figure.Action != round.Returning) return; // something not known yet
            if (figure.Action == round.Roaming && Walking.IsAtCrossing(figure)) Serve(figure.At, round.Serve);
            if (walking.Patrol(figure, building, round.Roaming)) Walking.Animate(figure, round.Image);
            else
            {
                building.Walker = 0;
                _city.DeleteFigure(figure);
            }
        }

        private void Serve((int X, int Y) at, Action<Building> serve)
        {
            foreach (var building in Around(at.X, at.Y, 1, Reach)) serve(building);
        }

        private IEnumerable<Building> Around(int x, int y, int size, int reach)
        {
            var ids = new HashSet<int>();
            for (int row = y - reach; row < y + size + reach; row++)
                for (int column = x - reach; column < x + size + reach; column++)
                    if (scene.Map.Contains(column, row) && _city.BuildingAt(column, row) is not 0 and var id) ids.Add(id);
            return ids.Select(_city.Building);
        }

        /// <summary>Every service is forgotten little by little.</summary>
        public void Decay()
        {
            foreach (var house in _city.Buildings().Where(b => b.IsHouse)) house.ForgetServices();
        }

        public void ReachWells()
        {
            var near = _city.Buildings().Where(b => b.Type == BuildingCatalog.Well)
                .SelectMany(well => Around(well.X, well.Y, well.Size, WellReach)).Select(b => b.Id).ToHashSet();
            foreach (var house in _city.Buildings().Where(b => b.IsHouse)) house.HasWell = near.Contains(house.Id);
        }
    }
}
