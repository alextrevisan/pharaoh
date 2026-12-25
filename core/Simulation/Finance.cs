using System;
using System.Linq;
using Pharaoh.Core.GameData;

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

        // What Egypt takes from a city with more than so many people: after a year of profit, and after one of loss.
        private static readonly (int People, int Profit, int Loss)[] Tributes =
            [(5000, 500, 200), (3000, 400, 200), (2000, 300, 200), (1000, 225, 100), (500, 150, 0), (-1, 50, 0)];

        private readonly SavedCity _city = scene.City;

        /// <summary>The last year ended in debt, so no tribute was paid.</summary>
        public bool IsTributeMissing => _city[FamilyFact.TributeMissing] != 0;

        /// <summary>What the workers get each month. The wages are for ten of them in a year.</summary>
        private int Payroll => _city.Employed * _city.Wages / 10 / SavedCity.MonthsPerYear;

        /// <summary>What the year costs if the wages and the workers stay as they are.</summary>
        public int ExpectedPayroll => _city.Accounts.ThisYear(Entry.Wages) + (SavedCity.MonthsPerYear - _city.CurrentMonth) * Payroll;

        public void TurnMonth()
        {
            CollectTaxes();
            Spend(Entry.Wages, Payroll);
            _city[PeopleFact.WagesThisYear] += _city.Wages;
            if (_city.Funds < 0) Spend(Entry.Interest, -_city.Funds * _city.Scenario.InterestRate / 100 / SavedCity.MonthsPerYear);
            _city.Family.TurnMonth();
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

            static int PeopleIn(Building[] houses) => houses.Sum(house => house.Population);
        }

        /// <summary>What the year brings if the houses go on as they are.</summary>
        public int ExpectedTaxes() => _city.Accounts.ThisYear(Entry.Taxes)
            + (SavedCity.MonthsPerYear - _city.CurrentMonth) * (Due(HousesOf(true, false)) + Due(HousesOf(true, true)));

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
            _city[PeopleFact.WagesLastYear] = _city[PeopleFact.WagesThisYear];
            _city[PeopleFact.WagesThisYear] = 0;
            _city.Family.TurnYear();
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
