using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// What the overseer of the granaries tells about the people: how many the city can feed, the line of the texts that
    /// compares it with what they eat, the granaries with workers, for how many months they have food and the line about it,
    /// the places in the houses, and the lines about those who come or leave. Arrivals are only told when there is no
    /// reason for them to be few, and war has a text of another section.
    /// </summary>
    public sealed record PopulationStanding(int Fed, int Balance, int Granaries, int MonthsOfFood, int Stock, int Room, int Migration, int? Reason, int Arrivals, bool IsAtWar);

    /// <summary>How the population of the city goes.</summary>
    internal static class Population
    {
        private const int MonthsPerYear = CityClock.MonthsPerYear, Load = 100;
        /// <summary>The line about the lack of places in the houses.</summary>
        public const int NoRoom = 20;
        private const int EnemiesToFear = 3, SlowFlow = 80, ManyArrivals = 5;

        // What a farm grows in a day, times these, is ten times what it gives in a month.
        private const int PlainPerDay = 48, MeadowPerDay = 64, FarmEmployees = 10;
        private const int PerHerdsman = 4, ShareOfRanches = 80;

        /// <summary>Nobody comes to live in a city with enemies in it.</summary>
        public static bool IsAtWar(SavedCity city) => city.Figures().Count(f => Fighters.IsEnemy(f.Type) || f.Type is Fleets.Transport or Fleets.Warship) > EnemiesToFear;

        /// <summary>The food that comes in a month, when the farms have all their workers.</summary>
        private static int FoodPerMonth(CityScene scene)
        {
            var city = scene.City;
            int plain = 0, meadow = 0, herdsmen = 0;
            foreach (var building in city.Buildings())
            {
                if (building.Type is BuildingCatalog.GrainFarm or BuildingCatalog.LettuceFarm or BuildingCatalog.PomegranateFarm or BuildingCatalog.ChickpeaFarm or BuildingCatalog.FigFarm)
                {
                    int grown = Farming.GrowthOf(scene, building, FarmEmployees);
                    if (scene.IsOnFloodplain(building)) plain += grown;
                    else meadow += grown;
                }
                else if (building is { Type: BuildingCatalog.CattleRanch, Workers: > 0, Progress: > 0 }) herdsmen += scene.Models[building.Type].Employees;
            }
            int imports = 0;
            foreach (var partner in city.Commerce.Partners.Where(partner => partner.IsOpen))
                for (int food = 1; food <= Building.FoodKinds; food++)
                    if (city.Commerce.OrderOf(food) is TradeOrder.Import or TradeOrder.ImportAsNeeded && partner.Sells(food))
                        imports += city.Commerce.UsualQuotaOf(partner, food) * Load / MonthsPerYear;
            return (plain * PlainPerDay + meadow * MeadowPerDay) / 10 + herdsmen * PerHerdsman * ShareOfRanches / 100 + imports
                + OfLastMonth(city, BuildingCatalog.HuntingLodge) + OfLastMonth(city, BuildingCatalog.FishingWharf);
        }

        /// <summary>What each lodge or wharf sent last month, for those that work now.</summary>
        private static int OfLastMonth(SavedCity city, int type)
        {
            var (places, food) = city.SentLastMonth(type);
            return places == 0 ? 0 : food / places * Working(city, type);
        }

        private static int Working(SavedCity city, int type) => city.Buildings().Count(b => b.Type == type && b.Workers > 0);

        public static void TurnMonth(SavedCity city)
        {
            foreach (int type in new[] { BuildingCatalog.HuntingLodge, BuildingCatalog.FishingWharf }) city.TurnMonthOfFood(type, Working(city, type));
            city.People.Record();
        }

        public static PopulationStanding Of(CityScene scene)
        {
            const int war = 26, coming = 25;
            var city = scene.City;
            int share = TempleComplexes.FoodShare(city);
            int fed   = FoodPerMonth(scene) * 100 / share, flow = city.People[PeopleFact.Flow];
            var granaries = city.Buildings().Where(b => b.Type == BuildingCatalog.Granary && b.Workers * 2 >= scene.Models[b.Type].Employees).ToArray();
            int stock = granaries.Sum(b => Enumerable.Range(1, Building.FoodKinds).Sum(b.GranaryStock)), eaten = city.Population * share / 100;
            int months = eaten > 0 ? stock / eaten : stock > 0 ? 1 : 0;

            bool isAtWar = IsAtWar(city), comes = city.People.ArrivalsThisMonth >= ManyArrivals, hasRoom = city.People[PeopleFact.Refused] == 0 && city.People.Room > 0;
            bool isSlow  = !comes && hasRoom && flow < SlowFlow;
            int? reason  = isAtWar || comes ? null : !hasRoom ? NoRoom : isSlow ? ReasonOf((Complaint)city.People[PeopleFact.Complaint]) : null;
            return new PopulationStanding(fed, BalanceOf(city.Population > 0 ? fed * 100 / city.Population : 0, flow), granaries.Length, months, StockOf(months, stock, eaten), city.People.Room,
                isAtWar || isSlow ? war : coming, reason, city.People.ArrivalsThisMonth, isAtWar);
        }

        /// <summary>Each one has a line for a city that stays as it is, another for one that people leave and another for one that they come to.</summary>
        private static int BalanceOf(int share, int flow) =>
            FirstBalance + StepOf(share) * 3 + (flow < 0 ? 1 : flow > 0 ? 2 : 0);
        private const int FirstBalance = 36;

        /// <summary>How much of what the people eat the city produces, from far too little, 0, to much more, 5.</summary>
        public static int StepOf(int share) => share switch { > 150 => 5, > 110 => 4, > 95 => 3, > 85 => 2, > 70 => 1, _ => 0 };

        private static int StockOf(int months, int stock, int eaten)
        {
            const int forMonths = 12, some = 13, none = 14, little = 15;
            return months > 0 ? forMonths : stock > eaten / 2 ? some : stock <= 0 ? none : little;
        }

        private static int ReasonOf(Complaint complaint) => complaint switch
        {
            Complaint.Wages => 21, Complaint.Jobs => 22, Complaint.Food => 23, Complaint.Taxes => 24, Complaint.Slums => 32, _ => 33,
        };

        /// <summary>How many people live in the houses of each level, from the crude huts to the estates.</summary>
        public static IReadOnlyList<int> ByLevel(SavedCity city)
        {
            var people = new int[Evolution.LastLevel + 1];
            foreach (var house in city.Buildings().Where(b => b.IsHouse)) people[Math.Clamp(house.Level, 0, Evolution.LastLevel)] += house.Population;
            return people;
        }
    }
}
