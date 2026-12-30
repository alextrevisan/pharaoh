using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>In the order of the texts of the original.</summary>
    public enum Rating { Culture, Prosperity, Monument, Kingdom }

    /// <summary>How the city does in culture, prosperity and standing in the kingdom, from 0 to 100.</summary>
    internal class Ratings(CityScene scene, Finance finance)
    {
        private const int Most = 100;
        private const int LateProgress = 2, KingdomOfOpenPlay = 50;
        private const int MonthsPerProsperity = 3;
        public const int PupilsPerSchool = 300, ReadersPerLibrary = 800;
        private const int OldestPupil = 13;
        private const int LastShantyLevel = 3, FirstManorLevel = 14;
        private const int MostShanties = 95, ManyManors = 10;

        /// <summary>What a service adds up to when it reaches none, less than 20%, 40%, 60% and 80% of the people, less than all and all.</summary>
        private sealed record Service(Func<Ratings, int> Coverage, int AlmostAll, params int[] Points);

        // In the order of the advice about them. Those with no coverage are not in the city yet.
        private static readonly Service[] Culture =
        [
            new(city => city.Shows(Entertainment.Juggler), Most, 5, 15, 25, 40, 55, 75, 100),
            new(city => city.Shows(Entertainment.Musician), Most, 10, 20, 30, 45, 60, 80, 100),
            new(city => city.Shows(Entertainment.Dancer), Most, 15, 25, 35, 50, 65, 85, 100),
            new(city => city.Shows(Entertainment.Player), Most, 50, 55, 65, 75, 85, 95, 100),
            new(_ => 0, Most, 70, 75, 80, 85, 90, 95, 100),   // zoo
            new(city => city.Worship(), Most, 0, 10, 25, 40, 60, 85, 100),
            new(city => city.Schools, Most, 40, 45, 50, 60, 75, 85, 100),
            new(city => city.Libraries, Most, 60, 65, 70, 75, 80, 90, 100),
            new(city => city.Dentists, 90, 15, 20, 25, 35, 50, 65, 100),
            new(city => city.Physicians, 90, 20, 25, 30, 40, 55, 70, 100),
            new(city => city.Mortuaries, Most, 35, 45, 55, 70, 85, 100, 100),
        ];

        private readonly SavedCity _city = scene.City;

        public void TurnMonth()
        {
            if (_city.Scenario.OpenPlay) _city.Ratings.Kingdom = KingdomOfOpenPlay;
            _city.Ratings.Culture = PointsIn(WorstService());
            if (_city.CurrentMonth % MonthsPerProsperity == 0)
                _city.Ratings.Prosperity = Math.Clamp(Math.Min(_city.Ratings.Prosperity + ProsperityChange().Change, HighestProsperity()), 0, Most);
        }

        /// <summary>What the year did to the standing in the kingdom: tribute, profit, the salary of the player and the progress in the mission.</summary>
        public void TurnYear()
        {
            // The first missions start with some patience.
            int change = _city.File.Mission is 0 or 1 ? 0 : -1;
            _city[FamilyFact.Events] = 0;
            if (finance.IsTributeMissing) change -= _city[FamilyFact.YearsWithoutTribute] switch { <= 1 => 3, 2 => 5, _ => 8 };
            else if (_city.Accounts.IncomeLastYear > _city.Accounts.SpentLastYear) change++;

            int above = _city.Family.SalaryRank - _city.Family.Rank;
            if (above > 0) change -= above;
            else if (above < 0 && _city.Family.SalaryRank != 0) change++;

            bool? isOnTime = MeetsMilestone();
            _city[FamilyFact.Delay] = isOnTime == false ? LateProgress : 0;
            change += isOnTime switch { true => 5, false => -LateProgress, null => 0 };

            ChangeKingdom(change);
            _city[FamilyFact.Trend]           = Math.Sign(_city.Ratings.Kingdom - _city[FamilyFact.KingdomLastYear]) + 1;
            _city[FamilyFact.KingdomLastYear] = _city.Ratings.Kingdom;
            if (TempleComplexes.IsOf(_city, Gods.Ra)) ChangeKingdom(1);
        }

        /// <summary>Whether the goals are as far as they should be in this year, or null if nothing is due in it.</summary>
        private bool? MeetsMilestone()
        {
            var goals = _city.Scenario;
            int due   = Array.FindIndex(goals.Milestones, years => years > 0 && _city.CurrentYear == goals.StartYear + years);
            if (due < 0) return null;
            int percent = (due + 1) * 25;
            return Meets(_city.Ratings.Culture, goals.Culture) && Meets(_city.Ratings.Prosperity, goals.Prosperity) && Meets(_city.Ratings.Monument, goals.Monument)
                && Meets(_city.Ratings.Kingdom, goals.Kingdom) && Meets(_city.Population, goals.Population);

            bool Meets(int value, int? goal) => value >= (goal ?? 0) * percent / 100;
        }

        /// <summary>Notes that an event harmed the standing in the kingdom, for the overseer to tell.</summary>
        public void Blame(int amount) => _city[FamilyFact.Events] = amount;

        public void ChangeKingdom(int change) => _city.Ratings.Kingdom = Math.Clamp(_city.Ratings.Kingdom + change, 0, Most);

        /// <summary>Lines of the section of texts about ratings, with what the overseer says of one of them.</summary>
        public int[] AdviceOn(Rating rating)
        {
            const int splendid = 65, firstService = 9, rising = 20, falling = 21, stagnant = 22, limitedByHouses = 23;
            const int monuments = 55;
            const int great = 90;
            int value = rating switch
            {
                Rating.Culture    => _city.Ratings.Culture,
                Rating.Prosperity => _city.Ratings.Prosperity,
                Rating.Monument   => _city.Ratings.Monument,
                _                 => _city.Ratings.Kingdom,
            };
            if (value > great) return [splendid + (int)rating];
            switch (rating)
            {
                case Rating.Culture:  return [firstService + WorstService()];
                case Rating.Monument: return [monuments];
                case Rating.Kingdom:  return [KingdomAdvice()];
            }
            var (change, reason) = ProsperityChange();
            if (change < 0) return [falling, reason];
            if (change > 0 && value >= HighestProsperity()) return [stagnant, limitedByHouses];
            return change == 0 ? [stagnant] : reason == 0 ? [rising] : [rising, reason];
        }

        /// <summary>What matters the most for the standing in the kingdom, by its line in the texts.</summary>
        private int KingdomAdvice()
        {
            int above  = _city.Family.SalaryRank - _city.Family.Rank;
            int excess = above <= 0 ? 0 : _city.Family.Rank == 0 ? above : above + 1;
            int years  = _city[FamilyFact.YearsWithoutTribute], events = _city[FamilyFact.Events];
            return excess >= 8 ? 33 : years >= 3 ? 34 : events >= 5 ? 35 : excess >= 5 ? 36 : years >= 2 ? 37 : events >= 3 ? 38 : excess >= 3 ? 39
                : finance.IsTributeMissing ? 40 : excess >= 2 ? 41 : _city[FamilyFact.Delay] != 0 ? 42 : excess != 0 ? 43
                : _city[FamilyFact.Trend] switch { 2 => 44, 1 => 45, _ => 32 };
        }

        /// <summary>The city is only as cultured as its worst service.</summary>
        private int WorstService() => Enumerable.Range(0, Culture.Length).MinBy(PointsIn);

        private int PointsIn(int service) => PointsOf(Culture[service], Culture[service].Coverage(this));

        private static int PointsOf(Service service, int coverage)
        {
            if (coverage <= 0) return service.Points[0];
            int[] limits = [20, 40, 60, 80, service.AlmostAll];
            int band = Array.FindIndex(limits, limit => coverage < limit);
            return band < 0 ? service.Points[^1] : service.Points[band + 1];
        }

        private int ShareOfPeople(long people) => _city.Population <= 0 ? 0 : (int)Math.Min(Most, people * 100 / _city.Population);

        private int Shows(int performer) => Entertainment.CoverageOf(_city, performer);

        public int Libraries => ShareOfPeople((long)ReadersPerLibrary * _city.Buildings().Count(b => b.Type == BuildingCatalog.Library && b.Workers > 0));

        public int Schools
        {
            get
            {
                int children = _city.People.Aged(0, OldestPupil), places = PupilsPerSchool * _city.Buildings().Count(b => b.Type == BuildingCatalog.ScribalSchool && b.Workers > 0);
                return children == 0 ? 0 : Math.Min(Most, places * Most / children);
            }
        }

        public int Dentists   => Visited(house => house.Dentist > 0);
        public int Physicians => Visited(house => house.Physician > 0);
        public int Mortuaries => Visited(house => house.Mortuary > 0);

        private int Visited(Func<Building, bool> isVisited) =>
            ShareOfPeople(_city.Buildings().Where(b => b.IsHouse && isVisited(b)).Sum(b => b.Population));

        /// <summary>The average of the gods the city knows.</summary>
        private int Worship()
        {
            var gods = Enumerable.Range(0, BuildingCatalog.Gods).Where(god => _city.Permissions.RoleOf(god) != 0).ToArray();
            if (gods.Length == 0) return 0;
            return gods.Sum(god => Gods.CoverageOf(_city, god)) / gods.Length;
        }

        /// <summary>How much it goes up or down, and the line about what holds it back the most, or zero.</summary>
        private (int Change, int Reason) ProsperityChange()
        {
            const int finances = 24, unemployment = 25, wages = 26, huts = 27, tribute = 28, workers = 30, trade = 31;
            var accounts = _city.Accounts;
            var houses   = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int construction = accounts.LastYear(Entry.Construction);
            // Neither tribute nor what was stolen or given away.
            int profit = accounts.IncomeLastYear - construction - accounts.LastYear(Entry.Imports) - accounts.LastYear(Entry.Wages)
                - accounts.LastYear(Entry.Interest) - accounts.LastYear(Entry.Salary);

            int change = 0, worst = 0, reason = 0;
            Add(profit > 0 ? 5 : profit + construction / 2 > 0 ? 3 : profit < 0 ? -8 : 0, finances);
            Add(Math.Sign(accounts.LastYear(Entry.Exports) - accounts.LastYear(Entry.Imports)), trade);
            if (_city.Workforce.Missing > 0) Add(-1, workers);
            else Add(_city.Workforce.Unemployment switch { < 5 => 2, < 10 => 0, < 15 => -1, < 20 => -2, _ => -3 }, unemployment);
            Add((_city.People[PeopleFact.WagesLastYear] / CityClock.MonthsPerYear - TempleComplexes.ExpectedWages(_city)) switch { > 5 => 2, > 0 => 1, 0 => 0, < -10 => -3, < -5 => -2, _ => -1 }, wages);
            if (houses.Select(house => house.Foods).DefaultIfEmpty().Max() < 2) change--; // the original does not say it
            if (ShareOfPeople(houses.Where(house => house.Level <= LastShantyLevel).Sum(house => house.Population)) > MostShanties) Add(-1, huts);
            if (ShareOfPeople(houses.Where(house => house.Level >= FirstManorLevel).Sum(house => house.Population)) > ManyManors) change += 2;
            if (finance.IsTributeMissing) Add(-1, tribute);
            return (change, reason);

            void Add(int part, int about)
            {
                change += part;
                if (part < worst) (worst, reason) = (part, about);
            }
        }

        /// <summary>No more than the average of the houses, by the people in them.</summary>
        public int HighestProsperity()
        {
            var houses = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            int people = houses.Sum(house => house.Population);
            return people == 0 ? 0 : houses.Sum(house => house.Population * scene.Models.House(house.Level).Prosperity) / people;
        }
    }
}
