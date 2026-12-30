using System;
using System.Linq;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The taxes, wages and interest of each month, and the tribute of each year. A house pays while it remembers the
    /// visit of a tax collector.
    /// </summary>
    internal class Finance(CityScene scene)
    {
        // The rate applies to half of what the table says.
        private const int TaxedPart = 2;
        private const int FirstNobleLevel = 14;
        private const int PartOfProfit = 4;
        private const int HelpArrived = 115, DebtRemains = 116, HelpForPharaoh = 117, YearInDebt = 121; // messages
        private const int ProsperityOfHelp = 3;

        // What each year in debt takes from the standing in the kingdom, on each difficulty.
        private static readonly int[][] DebtLosses =
        [
            [2, 5, 7, 10, 15, 20, 27, 35, 47, 50],
            [3, 7, 12, 20, 30, 35, 40, 45, 50, 50],
            [5, 10, 20, 35, 50],
            [10, 25, 40, 50],
            [15, 35, 50],
        ];


        // What Egypt takes from a city with more than so many people: after a year of profit, and after one of loss.
        private static readonly (int People, int Profit, int Loss)[] Tributes =
            [(5000, 500, 200), (3000, 400, 200), (2000, 300, 200), (1000, 225, 100), (500, 150, 0), (-1, 50, 0)];

        private readonly SavedCity _city = scene.City;

        /// <summary>A message for the player.</summary>
        public event Action<int>? Announced;

        /// <summary>The last year ended in debt, so no tribute was paid.</summary>
        public bool IsTributeMissing => _city[FamilyFact.TributeMissing] != 0;

        /// <summary>What the workers get each month. The wages are for ten of them in a year.</summary>
        private int Payroll => _city.Workforce.Employed * _city.Workforce.Wages / 10 / CityClock.MonthsPerYear;

        /// <summary>What the year costs if the wages and the workers stay as they are.</summary>
        public int ExpectedPayroll => _city.Accounts.ThisYear(Entry.Wages) + (CityClock.MonthsPerYear - _city.CurrentMonth) * Payroll;

        /// <summary>Ra lowers it.</summary>
        private int InterestRate => Math.Max(0, _city.Scenario.InterestRate - (TempleComplexes.IsOf(_city, Gods.Ra) ? InterestSaved : 0));
        private const int InterestSaved = 5;

        public void TurnMonth()
        {
            CollectTaxes();
            Spend(Entry.Wages, Payroll);
            _city.People[PeopleFact.WagesThisYear] += _city.Workforce.Wages;
            if (_city.Funds < 0) Spend(Entry.Interest, -_city.Funds * InterestRate / 100 / CityClock.MonthsPerYear);
            _city.Family.TurnMonth();
            CountDebt();
        }

        private void CountDebt()
        {
            if (_city.Funds >= 0)
            {
                (_city[FamilyFact.MonthsInDebt], _city[FamilyFact.YearsInDebt]) = (0, 0);
                return;
            }
            if (++_city[FamilyFact.MonthsInDebt] % CityClock.MonthsPerYear != 0) return;
            var losses = DebtLosses[_city.Difficulty];
            int years  = ++_city[FamilyFact.YearsInDebt];
            _city.Ratings.Kingdom = Math.Max(0, _city.Ratings.Kingdom - losses[Math.Min(years, losses.Length) - 1]);
            Announced?.Invoke(YearInDebt);
        }

        /// <summary>Pharaoh helps a city that falls into debt, but only once.</summary>
        public void HelpInDebt()
        {
            if (_city.Funds >= 0) _city[FamilyFact.DebtTold] = 0;
            else if (_city[FamilyFact.HelpTaken] == 0) SendHelp();
            else if (_city[FamilyFact.DebtTold] == 0)
            {
                _city[FamilyFact.DebtTold] = 1;
                Announced?.Invoke(DebtRemains);
            }
        }

        private void SendHelp()
        {
            int help = SavedCity.MoneyOn(_city.Difficulty, _city.Scenario.Help);
            _city[FamilyFact.HelpTaken] = 1;
            if (help <= 0) return;
            _city.Funds += help;
            _city.Accounts.Add(Entry.Donations, help);
            bool isPharaoh = _city.Family.Rank >= Family.HighestRank;
            if (!isPharaoh) _city.Ratings.Prosperity = Math.Max(0, _city.Ratings.Prosperity - ProsperityOfHelp);
            Announced?.Invoke(isPharaoh ? HelpForPharaoh : HelpArrived);
        }

        private void Spend(Entry entry, int amount)
        {
            _city.Funds -= amount;
            _city.Accounts.Add(entry, amount);
        }

        private void CollectTaxes()
        {
            var accounts = _city.Accounts;
            var (people, nobles, others, otherNobles) = (HousesOf(true, false), HousesOf(true, true), HousesOf(false, false), HousesOf(false, true));

            int taxes = Due(people) + Due(nobles);
            _city.Funds += taxes;
            accounts.Add(Entry.Taxes, taxes);
            accounts.Uncollected += Due(others) + Due(otherNobles);
            accounts.SetTaxed(PeopleIn(people), PeopleIn(nobles), PeopleIn(others), PeopleIn(otherNobles));

            foreach (var each in people.Concat(nobles))
            {
                var house = each;
                house.PaidThisYear += house.Population * scene.Models.House(house.Level).Tax * accounts.TaxRate * (10000 / 100 / TaxedPart);
            }

            static int PeopleIn(Building[] houses) => houses.Sum(house => house.Population);
        }

        /// <summary>What the year brings if the houses go on as they are.</summary>
        public int ExpectedTaxes() => _city.Accounts.ThisYear(Entry.Taxes)
            + (CityClock.MonthsPerYear - _city.CurrentMonth) * (Due(HousesOf(true, false)) + Due(HousesOf(true, true)));

        private Building[] HousesOf(bool isTaxed, bool isNoble) => _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }
            && b.TaxCoverage > 0 == isTaxed && b.Level >= FirstNobleLevel == isNoble).ToArray();

        /// <summary>What a house pays each month.</summary>
        public static int DueFrom(CityScene scene, Building house) =>
            house.Population * scene.Models.House(house.Level).Tax / TaxedPart * scene.City.Accounts.TaxRate / 100;

        private int Due(Building[] houses) =>
            houses.Sum(house => house.Population * scene.Models.House(house.Level).Tax) / TaxedPart * _city.Accounts.TaxRate / 100;

        public void TurnYear()
        {
            var accounts = _city.Accounts;
            accounts.TurnYear();
            foreach (var each in _city.Buildings().Where(b => b.IsHouse))
            {
                var house = each;
                house.PaidThisYear = 0;
            }
            _city.People[PeopleFact.WagesLastYear] = _city.People[PeopleFact.WagesThisYear];
            _city.People[PeopleFact.WagesThisYear] = 0;
            _city.Family.TurnYear();
            _city.TurnYearOfRobberies();
            // Pharaoh pays to nobody.
            bool pays = _city.Family.Rank < Family.HighestRank, isMissing = pays && _city.Funds <= 0;
            _city[FamilyFact.TributeMissing]      = isMissing ? 1 : 0;
            _city[FamilyFact.YearsWithoutTribute] = isMissing ? _city[FamilyFact.YearsWithoutTribute] + 1 : 0;
            if (pays && !isMissing)
            {
                int profit = accounts.IncomeLastYear - accounts.SpentLastYear;
                var usual  = Tributes.First(tribute => _city.Population > tribute.People);
                int due    = profit > 0 ? Math.Max(usual.Profit, profit / PartOfProfit) : usual.Loss;
                _city.Funds -= due;
                accounts.PayTribute(due);
            }
            accounts.SetBalance(_city.Funds);
        }
    }
}
