using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Finds and shares out workers. Each building sends recruiters to walk past inhabited houses; those that find
    /// some get workers, shared within the sector by how many houses each one reached.
    /// </summary>
    internal class Labor(CityScene scene, Walking walking)
    {
        private const int Working = 60; // percentage of the adults
        private const int FirstWorkingAge = 20, LastWorkingAge = 49;
        private const int FewHouses = 50, FewHousesForSome = 100;
        private const int RoamLength = 384, RecruiterImage = 10591;
        private const int WholeShare = 10000, ManorLevel = 14;
        private const int WellKnown = 100; // houses that a building counts as having found when everybody hears about work

        /// <summary>
        /// A choice of the player, which the original does not have: whoever is out of work hears about every building that a road
        /// links to the kingdom, and nobody has to go looking for houses.
        /// </summary>
        public bool IsShared { get; set; }

        private static readonly HashSet<int> NeedsMoreHouses =
        [
            BuildingCatalog.Police, BuildingCatalog.Architect, BuildingCatalog.Firehouse, BuildingCatalog.Courthouse, BuildingCatalog.StorageYard,
            BuildingCatalog.Granary, BuildingCatalog.Recruiter, BuildingCatalog.Academy, BuildingCatalog.HuntingLodge,
        ];

        // When there are too few and the player set no priorities: how many each sector takes at a time.
        private static readonly (Sector Sector, int Workers)[] Turns =
        [
            (Sector.Infrastructure, 3), (Sector.Health, 1), (Sector.Military, 2), (Sector.Food, 4), (Sector.Industry, 2),
            (Sector.Entertainment, 1), (Sector.Religion, 1), (Sector.Education, 1), (Sector.Government, 1),
        ];

        private readonly SavedCity _city = scene.City;

        private int EmployeesOf(Building building) => building.IsClosed ? 0 : PlacesOf(building);

        /// <summary>How many people it has work for, or zero if it finds nobody by itself.</summary>
        public int PlacesOf(Building building) =>
            building.IsHouse || BuildingCatalog.IsFarm(building.Type) && scene.IsOnFloodplain(building) || Venues.Has(building.Type) && !building.IsFirstStage || TempleComplex.IsAnotherHall(building)
                ? 0 : scene.Models[building.Type].Employees;

        /// <summary>The houses found are forgotten little by little.</summary>
        public void ForgetHouses()
        {
            foreach (var building in _city.Buildings())
                if (building.HousesFound > 0) building.HousesFound--;
        }

        public void ShareWorkers()
        {
            var employers = _city.Buildings().Where(building => EmployeesOf(building) > 0).ToArray();
            foreach (var building in employers) building.Sector = BuildingCatalog.Find(building.Type)?.Sector ?? building.Sector;
            if (IsShared)
                foreach (var building in employers) building.HousesFound = building.HasRoad ? WellKnown : 0;

            int able = _city.PeopleAged(FirstWorkingAge, LastWorkingAge) * Working / 100, serving = ServingShare(), workforce = able * serving / 100;
            var active    = employers.Where(b => b.HousesFound > 0 && b.Sector != Sector.None).ToLookup(b => b.Sector);
            var needs     = active.ToDictionary(sector => sector.Key, sector => sector.Sum(EmployeesOf));
            var shares    = Share(needs, workforce);

            foreach (var sector in Turns.Select(turn => turn.Sector))
                _city.SetSector(sector, needs.GetValueOrDefault(sector), shares.GetValueOrDefault(sector),
                    active[sector].Sum(b => b.HousesFound), active[sector].Count());
            _city.SetWorkforce(able, serving, workforce, shares.Values.Sum(), needs.Values.Sum());

            foreach (var building in employers.Where(b => b.HousesFound <= 0)) building.Workers = 0;
            foreach (var sector in active) Employ(sector.ToArray(), shares[sector.Key]);
        }

        /// <summary>Nobody works in the manors and the estates: the percentage of the people that live in the other houses.</summary>
        private int ServingShare()
        {
            var houses = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int people = houses.Sum(house => house.Population);
            return people == 0 ? 0 : houses.Where(house => house.Level < ManorLevel).Sum(house => house.Population) * 100 / people;
        }

        private Dictionary<Sector, int> Share(Dictionary<Sector, int> needs, int workforce)
        {
            if (needs.Values.Sum() <= workforce) return needs;

            var shares = needs.ToDictionary(need => need.Key, _ => 0);
            foreach (var sector in needs.Keys.Where(sector => _city.PriorityOf(sector) > 0).OrderBy(_city.PriorityOf))
                Give(sector, needs[sector]);
            while (workforce > 0 && shares.Any(share => share.Value < needs[share.Key]))
                foreach (var (sector, workers) in Turns)
                    if (needs.ContainsKey(sector)) Give(sector, workers);
            return shares;

            void Give(Sector sector, int workers)
            {
                int given = Math.Min(workers, Math.Min(workforce, needs[sector] - shares[sector]));
                shares[sector] += given;
                workforce      -= given;
            }
        }

        private void Employ(Building[] buildings, int workers)
        {
            int houses = buildings.Sum(building => building.HousesFound);
            int needed = buildings.Sum(EmployeesOf), left = workers;
            foreach (var building in buildings)
            {
                building.ShareOfHouses = (int)((long)building.HousesFound * WholeShare / houses);
                int most = EmployeesOf(building);
                building.Workers = workers >= needed ? most : Math.Min(most, Math.Min(left, workers * building.ShareOfHouses / WholeShare));
                left -= building.Workers;
            }
            foreach (var building in buildings)
            {
                int extra = Math.Min(left, EmployeesOf(building) - building.Workers);
                building.Workers += extra;
                left             -= extra;
            }
        }

        /// <summary>Sends someone to look for houses, unless there is one out already or enough houses are known.</summary>
        public void SendRecruiter(Building building)
        {
            if (IsShared || _city.Population == 0 || building.HousesFound > (NeedsMoreHouses.Contains(building.Type) ? FewHousesForSome : FewHouses)
                || building.Recruiter != 0 || Services.IsWaiting(building) || EmployeesOf(building) == 0
                || walking.Appear(Figure.Recruiter, building.Road, FigureAction.Roaming) is not { } figure) return;
            building.Recruiter = figure.Id;
            figure.Image = RecruiterImage;
            walking.StartRoaming(figure, building, RoamLength);
        }

        public void MoveRecruiter(Figure figure)
        {
            var building = _city.Building(figure.Building);
            if (!building.InUse || building.Recruiter != figure.Id || IsShared)
            {
                if (building.InUse && building.Recruiter == figure.Id) building.Recruiter = 0;
                _city.DeleteFigure(figure);
                return;
            }
            if (Walking.IsAtCrossing(figure))
                building.Find(HousesAround(figure.At)
                    // With no way to the first road, the original looks around twice before setting out.
                    * (figure is { Action: FigureAction.Roaming, IsWandering: true, RoamLength: 0 } ? 2 : 1));
            if (!walking.Patrol(figure, building, FigureAction.Roaming))
            {
                building.Recruiter = 0;
                _city.DeleteFigure(figure);
                return;
            }
            Walking.Animate(figure, RecruiterImage);
        }

        private int HousesAround((int X, int Y) at)
        {
            int houses = 0;
            for (int y = at.Y - Construction.RoadReach; y <= at.Y + Construction.RoadReach; y++)
                for (int x = at.X - Construction.RoadReach; x <= at.X + Construction.RoadReach; x++)
                    if (scene.Map.Contains(x, y) && _city.BuildingAt(x, y) is not 0 and var id
                        && _city.Building(id) is { IsHouse: true, Population: > 0 }) houses++;
            return houses;
        }
    }
}
