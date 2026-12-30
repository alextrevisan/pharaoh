using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// A row of the reports about the services: the buildings with workers, the shows going on in them, how many people
    /// they are enough for and the percentage of the city that this is.
    /// </summary>
    public readonly record struct ServiceStanding(int Working, int Shows, int People, int Coverage);

    /// <summary>What the overseer of public health tells. The advice is the line of the texts about health.</summary>
    public sealed record HealthStanding(IReadOnlyList<ServiceStanding> Services, int Apothecaries, int Outbreaks, int Foods, int Advice);

    /// <summary>What the overseers of public health, of learning and of diversions tell about the services of the city.</summary>
    internal static class PublicServices
    {
        private const int PeoplePerZoo = 7500, Most = 100;

        // Those who perform, in the order of the report. The zoo is the last one.
        private static readonly int[] Performers = [Entertainment.Juggler, Entertainment.Musician, Entertainment.Dancer, Entertainment.Player];

        /// <summary>
        /// How many houses lack each service, now or for the next level, and which services some house needs and has.
        /// Only the first thing that a house lacks counts.
        /// </summary>
        private sealed class Demand
        {
            public int NoShows, FewShows, FewSchools, NoSchools, NoDentist, FewMagistrates, NoMagistrate, NoHealth;
            public bool HasSchools, HasLibraries, HasDentists, HasMagistrates, HasManyMagistrates, HasHealth;

            public Demand(SavedCity city, BuildingModels models)
            {
                foreach (var house in city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
                {
                    var model = models.House(house.Level);
                    if (IsServed(house, model) && house.Level < Evolution.LastLevel && house.Desirability >= model.EvolvesAt) IsServed(house, models.House(house.Level + 1));
                }
            }

            private bool IsServed(Building house, HouseModel model)
            {
                if (model.Water > 1 && house.Water == 0 || model.Water == 1 && house is { Water: 0, HasWell: false }) return false;
                if (house.Entertainment < model.Entertainment) return Count(ref (house.Entertainment == 0 ? ref NoShows : ref FewShows));
                if (house.Education < model.Education) return Count(ref (house.Education == 0 ? ref NoSchools : ref FewSchools));
                HasSchools   |= model.Education is 1 or 2;
                HasLibraries |= model.Education == 2;
                if (house.Gods < model.Religion) return false;
                if (house.Dentist < model.Dentist) return Count(ref NoDentist);
                HasDentists |= model.Dentist == 1;
                if (house.Magistrate < model.Magistrate) return Count(ref (house.Magistrate == 0 ? ref NoMagistrate : ref FewMagistrates));
                HasMagistrates     |= model.Magistrate is 1 or 2;
                HasManyMagistrates |= model.Magistrate == 2;
                if (house.Health < model.Health) return model.Health <= 1 && Count(ref NoHealth);
                HasHealth |= model.Health >= 1;
                return true;
            }

            private static bool Count(ref int houses)
            {
                houses++;
                return false;
            }
        }

        public static HealthStanding Health(SavedCity city, BuildingModels models, Ratings ratings)
        {
            ServiceStanding Of(int type, int coverage) => new(Working(city, type), 0, city.Population * coverage / Most, coverage);
            return new HealthStanding(
            [
                Of(BuildingCatalog.Physician, ratings.Physicians), Of(BuildingCatalog.Dentist, ratings.Dentists), Of(BuildingCatalog.Mortuary, ratings.Mortuaries),
            ], Working(city, BuildingCatalog.Apothecary), city.Ratings.Malarias, Foods(city, models), HealthAdvice(new Demand(city, models)));
        }

        /// <summary>
        /// The original takes the need of a magistrate for one of a physician or of a mortuary, and the need of these for
        /// one of an apothecary. The lines are kept as they come there.
        /// </summary>
        private static int HealthAdvice(Demand demand)
        {
            const int physicians = 7, dentists = 9, apothecaries = 11, mortuaries = 13, none = 15;
            var (houses, line) = demand.FewMagistrates < demand.NoMagistrate ? (demand.NoMagistrate, mortuaries + (demand.HasManyMagistrates ? 1 : 0))
                : demand.FewMagistrates > 0 ? (demand.FewMagistrates, physicians + (demand.HasMagistrates ? 1 : 0)) : (0, none);
            if (demand.NoDentist > houses) (houses, line) = (demand.NoDentist, dentists + (demand.HasDentists ? 1 : 0));
            return demand.NoHealth > houses ? apothecaries + (demand.HasHealth ? 1 : 0) : line;
        }

        /// <summary>The kinds of food in the granaries with at least half of the workers and in the houses.</summary>
        private static int Foods(SavedCity city, BuildingModels models)
        {
            var granaries = city.Buildings().Where(b => b.Type == BuildingCatalog.Granary && b.Workers * 2 >= models[BuildingCatalog.Granary].Employees).ToArray();
            var houses    = city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray();
            return Enumerable.Range(1, Building.FoodKinds).Count(food => granaries.Any(b => b.GranaryStock(food) > 0) || houses.Any(b => b.FoodStock(food) > 0));
        }

        /// <summary>The schools and the libraries, and the line of the texts about learning.</summary>
        public static (IReadOnlyList<ServiceStanding> Services, int Advice) Learning(SavedCity city, BuildingModels models, Ratings ratings)
        {
            int schools = Working(city, BuildingCatalog.ScribalSchool), libraries = Working(city, BuildingCatalog.Library);
            return ([new(schools, 0, schools * Ratings.PupilsPerSchool, ratings.Schools), new(libraries, 0, libraries * Ratings.ReadersPerLibrary, ratings.Libraries)],
                LearningAdvice(new Demand(city, models), ratings));
        }

        private static int LearningAdvice(Demand demand, Ratings ratings)
        {
            const int schools = 19, libraries = 21, both = 23, tooEarly = 24, enough = 25, moreSchools = 26, moreLibraries = 27;
            if (demand.FewSchools > demand.NoSchools) return schools + (demand.HasSchools ? 1 : 0);
            if (demand.FewSchools < demand.NoSchools) return libraries + (demand.HasLibraries ? 1 : 0);
            if (demand.FewSchools > 0) return both;
            if (!demand.HasSchools) return tooEarly;
            if (!demand.HasLibraries) return ratings.Schools < Most ? moreSchools : enough;
            return ratings.Schools > ratings.Libraries ? moreLibraries : moreSchools;
        }

        /// <summary>Those who perform and the zoos, and the line of the texts about diversions.</summary>
        public static (IReadOnlyList<ServiceStanding> Services, int Advice) Diversions(SavedCity city, BuildingModels models)
        {
            var services = Performers.Select(performer => new ServiceStanding(Entertainment.OpenPlaces(city, performer), city.Buildings().Count(b => IsPerforming(b, performer)),
                Entertainment.PeoplePerPlace(performer) * Entertainment.OpenPlaces(city, performer), Entertainment.CoverageOf(city, performer))).ToList();
            int zoos = Working(city, BuildingCatalog.Zoo), people = zoos * PeoplePerZoo;
            services.Add(new(zoos, city.Buildings().Count(b => b.Type == BuildingCatalog.Zoo && b.DaysOfJugglers > 0), people,
                city.Population > 0 ? (int)Math.Min(Most, people * 100L / city.Population) : 0));
            return (services, DiversionsAdvice(city, new Demand(city, models)));
        }

        private static bool IsPerforming(Building place, int performer) => Entertainment.IsPlaceOf(place, performer) && performer switch
        {
            Entertainment.Musician => place.DaysOfMusic > 0,
            Entertainment.Dancer   => place.DaysOfDance > 0,
            _                      => place.DaysOfJugglers > 0,
        };

        private static int DiversionsAdvice(SavedCity city, Demand demand)
        {
            const int tooEarly = 7, enough = 8, moreKinds = 9, noAccess = 10, moreJugglers = 11, senet = 14;
            if (demand.NoShows > demand.FewShows) return noAccess;
            if (demand.FewShows == 0)
            {
                var houses = city.Buildings().Where(b => b.IsHouse).ToArray();
                return houses.Length > 0 && houses.Sum(house => house.Entertainment) / houses.Length > 0 ? enough : tooEarly;
            }
            // The performer that the most stages wait for. Large venues weigh more, and senet houses and zoos the most.
            const int ofOther = 100;
            var missing = Performers.Select(performer => city.Buildings().Where(b => Entertainment.IsPlaceOf(b, performer) && !IsPerforming(b, performer)).Sum(b => b.Type switch
            {
                BuildingCatalog.Booth     => 1,
                BuildingCatalog.Bandstand => 2,
                BuildingCatalog.Pavilion  => 3,
                _                         => ofOther,
            })).Append(city.Buildings().Count(b => b.Type == BuildingCatalog.Zoo && b.DaysOfJugglers == 0) * ofOther).ToArray();
            int worst = missing.Max();
            return worst == 0 ? moreKinds : Math.Min(senet, moreJugglers + Array.IndexOf(missing, worst));
        }

        private static int Working(SavedCity city, int type) => city.Buildings().Count(b => b.Type == type && b.Workers > 0);
    }
}
