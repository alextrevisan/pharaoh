using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How the city does in culture, prosperity and standing in the kingdom, from 0 to 100.</summary>
    internal class Ratings(CityScene scene, Finance finance)
    {
        private const int Most = 100;
        private const int MonthsPerProsperity = 3;
        private const int PeoplePerTemple = 750, PeoplePerPatronTemple = 375;
        private const int LastShantyLevel = 3, FirstManorLevel = 14;
        private const int MostShanties = 95, ManyManors = 10;

        /// <summary>What a service adds up to when it reaches none, less than 20%, 40%, 60% and 80% of the people, less than all and all.</summary>
        private sealed record Service(Func<Ratings, int> Coverage, int AlmostAll, params int[] Points);

        // In the order of the advice about them. Those with no coverage are not in the city yet.
        private static readonly Service[] Culture =
        [
            new(city => city.Stages(BuildingCatalog.Booth, 400), Most, 5, 15, 25, 40, 55, 75, 100),
            new(city => city.Stages(BuildingCatalog.Bandstand, 350), Most, 10, 20, 30, 45, 60, 80, 100),
            new(_ => 0, Most, 15, 25, 35, 50, 65, 85, 100),   // dancers
            new(_ => 0, Most, 50, 55, 65, 75, 85, 95, 100),   // senet
            new(_ => 0, Most, 70, 75, 80, 85, 90, 95, 100),   // zoo
            new(city => city.Worship(), Most, 0, 10, 25, 40, 60, 85, 100),
            new(_ => 0, Most, 40, 45, 50, 60, 75, 85, 100),   // schools
            new(_ => 0, Most, 60, 65, 70, 75, 80, 90, 100),   // libraries
            new(city => city.Visited(house => house.Dentist > 0), 90, 15, 20, 25, 35, 50, 65, 100),
            new(city => city.Visited(house => house.Physician > 0), 90, 20, 25, 30, 40, 55, 70, 100),
            new(_ => 0, Most, 35, 45, 55, 70, 85, 100, 100),  // mortuaries
        ];

        private readonly SavedCity _city = scene.City;

        public void TurnMonth()
        {
            _city.Culture = Culture.Min(service => PointsOf(service, service.Coverage(this)));
            if (_city.CurrentMonth % MonthsPerProsperity == 0)
                _city.Prosperity = Math.Clamp(Math.Min(_city.Prosperity + ProsperityChange(), HighestProsperity()), 0, Most);
        }

        public void TurnYear()
        {
            // The first missions leave it alone.
            if (_city.File.Mission is 0 or 1) return;
            var accounts = _city.Accounts;
            int change   = -1;
            if (finance.IsTributeMissing) change -= 3;
            else if (accounts.IncomeLastYear > accounts.SpentLastYear) change++;
            _city.Kingdom = Math.Clamp(_city.Kingdom + change, 0, Most);
        }

        private static int PointsOf(Service service, int coverage)
        {
            if (coverage <= 0) return service.Points[0];
            int[] limits = [20, 40, 60, 80, service.AlmostAll];
            int band = Array.FindIndex(limits, limit => coverage < limit);
            return band < 0 ? service.Points[^1] : service.Points[band + 1];
        }

        private int ShareOfPeople(long people) => _city.Population <= 0 ? 0 : (int)Math.Min(Most, people * 100 / _city.Population);

        private int Stages(int type, int people) => ShareOfPeople((long)people * _city.Buildings().Count(b => b.Type == type
            && scene.StagesOf(b)[0].Workers > 0));

        private int Visited(Func<Building, bool> isVisited) =>
            ShareOfPeople(_city.Buildings().Where(b => b.IsHouse && isVisited(b)).Sum(b => b.Population));

        /// <summary>The average of the gods the city knows. The patron asks for twice as many temples.</summary>
        private int Worship()
        {
            var gods = Enumerable.Range(0, BuildingCatalog.Gods).Where(god => _city.Permissions.RoleOf(god) != 0).ToArray();
            if (gods.Length == 0) return 0;
            return gods.Sum(god => ShareOfPeople((_city.Permissions.RoleOf(god) == Permissions.Patron ? PeoplePerPatronTemple : PeoplePerTemple)
                * _city.Buildings().LongCount(b => b.Type == BuildingCatalog.FirstTemple + god && b.Workers > 0))) / gods.Length;
        }

        private int ProsperityChange()
        {
            var accounts = _city.Accounts;
            var houses   = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int construction = accounts.LastYear(Entry.Construction);
            // Neither tribute nor what was stolen or given away.
            int profit = accounts.IncomeLastYear - construction - accounts.LastYear(Entry.Imports) - accounts.LastYear(Entry.Wages)
                - accounts.LastYear(Entry.Interest) - accounts.LastYear(Entry.Salary);

            int change = profit > 0 ? 5 : profit + construction / 2 > 0 ? 3 : profit < 0 ? -8 : 0;
            change += Math.Sign(accounts.LastYear(Entry.Exports) - accounts.LastYear(Entry.Imports));
            change += _city.WorkersNeeded > 0 ? -1 : _city.Unemployment switch { < 5 => 2, < 10 => 0, < 15 => -1, < 20 => -2, _ => -3 };
            if (houses.Select(house => house.Foods).DefaultIfEmpty().Max() < 2) change--;
            if (ShareOfPeople(houses.Where(house => house.Level <= LastShantyLevel).Sum(house => house.Population)) > MostShanties) change--;
            if (ShareOfPeople(houses.Where(house => house.Level >= FirstManorLevel).Sum(house => house.Population)) > ManyManors) change += 2;
            if (finance.IsTributeMissing) change--;
            return change;
        }

        /// <summary>No more than the average of the houses, by the people in them.</summary>
        private int HighestProsperity()
        {
            var houses = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int people = houses.Sum(house => house.Population);
            return people == 0 ? 0 : houses.Sum(house => house.Population * scene.Models.House(house.Level).Prosperity) / people;
        }
    }
}
