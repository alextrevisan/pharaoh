using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What bothers people the most.</summary>
    internal enum Complaint { None, Food, Jobs, Taxes, Wages, Slums }

    /// <summary>
    /// How people feel, from 0 to 100. Twice a month every house feels better or worse with the food it has, the jobs,
    /// the taxes and the wages of the city. While the city is small they are always content.
    /// </summary>
    internal class Mood(CityScene scene, TaxTolerance taxes)
    {
        /// <summary>The days when it changes.</summary>
        public const int FirstDay = 0, SecondDay = 8;

        private const int Village = 200, Town = 300, NewcomersJoy = 10, OfNobody = 60;
        private const int Most = 100, Bad = 50, JoyOfBast = 10;
        private const int ComplexOfBast = BuildingCatalog.FirstComplex + BuildingCatalog.Gods - 1;
        private const int MissionsWithoutWarnings = 2;
        private const int LongestHunger = 3;
        private const int ResidenceLevel = 10, ManorLevel = 14, HutLevel = 1;

        // Lines of the warnings.
        private const int Loathed = 103, FirstMood = 104, Idolized = 114;

        // How people start, in each level of difficulty.
        private static readonly int[] Starts = [80, 70, 60, 55, 50];

        private readonly SavedCity _city = scene.City;

        public TaxTolerance Taxes { get; set; } = taxes;

        /// <summary>The line of a warning about how people feel or why.</summary>
        public event Action<int>? Warned;

        public void Update()
        {
            var houses = _city.Buildings().Where(b => b.IsHouse).ToArray();
            bool isTown  = _city.Population >= Town;
            int start    = Starts[_city.Difficulty];
            int ofJobs   = isTown ? OfJobs(_city.Workforce.Unemployment) : 0;
            int ofTaxes  = isTown ? Taxes.For(_city.Accounts.TaxRate, _city.Accounts.Registered) : 0;
            int ofWages  = isTown ? OfWages(_city.Workforce.Wages - TempleComplexes.ExpectedWages(_city)) : 0;
            int ofSlums  = _city.People.IsTimeForSlums ? OfSlums(houses) : 0;
            _city.People.IsTimeForSlums = !_city.People.IsTimeForSlums;

            int hungry = 0, eaters = 0, slums = 0, homes = 0;
            foreach (var each in houses)
            {
                var house = each;
                if (!isTown) house.CrimeRisk = 0;
                if (house.Population == 0 || !isTown)
                {
                    house.Spirits = start + (house.Population == 0 || _city.Population < Village ? NewcomersJoy : 0);
                    continue;
                }
                homes++;
                house.CrimeRisk += scene.Models.House(house.Level).Crime;
                int change;
                if (scene.Models.House(house.Level).Foods > 0)
                {
                    change  = OfFood(house);
                    hungry += change;
                    eaters++;
                }
                else
                {
                    house.Hunger = 0;
                    change       = ofSlums;
                    slums       += change;
                }
                house.Spirits = Math.Clamp(house.Spirits + ofJobs + ofTaxes + ofWages + change, 0, Most);
            }

            var inhabited = houses.Where(b => b.Population > 0).ToArray();
            int mood      = inhabited.Length > 0 ? inhabited.Sum(house => house.Spirits) / inhabited.Length : OfNobody;
            if (inhabited.Length > 0 && _city.Buildings().Any(b => b is { Type: ComplexOfBast, Altars: >= 2 })) mood = Math.Min(Most, mood + JoyOfBast);
            // The first of the worst ones, as long as it is bad.
            var worst = new[]
                {
                    (Complaint.Food, eaters > 0 ? hungry / eaters : 0), (Complaint.Jobs, ofJobs), (Complaint.Taxes, ofTaxes), (Complaint.Wages, ofWages),
                    (Complaint.Slums, homes > 0 ? slums / homes : 0),
                }.MinBy(each => each.Item2);
            // As in the original, the last complaint stays when there is none.
            if (worst.Item2 < 0) _city.People[PeopleFact.Complaint] = (int)worst.Item1;
            Tell(mood);
            _city.People[PeopleFact.Mood] = _city.People[PeopleFact.LastMood] = mood;
        }

        private void Tell(int mood)
        {
            if (_city.File.Mission is >= 0 and < MissionsWithoutWarnings || _city.Population <= Town || mood / 10 == _city.People[PeopleFact.LastMood] / 10) return;
            Warned?.Invoke(mood <= 0 ? Loathed : mood >= Most ? Idolized : FirstMood + mood / 10);
            if (mood < Bad && _city.People[PeopleFact.Complaint] is not 0 and var complaint) Warned?.Invoke(Idolized + complaint);
        }

        private static int OfJobs(int unemployment) => unemployment switch { > 25 => -3, > 17 => -2, > 10 => -1, < 5 => 1, _ => 0 };

        private static int OfWages(int difference) => difference switch
        {
            > 7 => 4, > 4 => 3, > 1 => 2, 1 => 1, 0 => 0, _ => Math.Min(-1, difference / 2),
        };

        private static int OfFood(Building house)
        {
            if (house.FoodsEaten > 0)
            {
                house.Hunger = 0;
                return Math.Min(2, (int)house.FoodsEaten);
            }
            house.Hunger = (byte)Math.Min(LongestHunger, house.Hunger + 1);
            return -house.Hunger;
        }

        /// <summary>Those who live in huts resent the good houses of others, less so if there are many huts.</summary>
        private int OfSlums(Building[] houses)
        {
            int inHuts = houses.Where(house => house.Level <= HutLevel).Sum(house => house.Population);
            int share  = _city.Population > 0 ? inHuts * 100 / _city.Population : 0;
            bool Has(int level) => houses.Any(house => house.Level >= level && house.Population > 0);
            if (Has(ManorLevel)) return share switch { > 56 => 0, >= 40 => -3, >= 26 => -4, >= 10 => -5, _ => -6 };
            if (Has(ResidenceLevel)) return share switch { > 56 => 0, >= 40 => -2, >= 26 => -3, >= 10 => -4, _ => -5 };
            return share switch { >= 40 => 0, >= 26 => -1, >= 10 => -2, _ => -3 };
        }
    }
}
