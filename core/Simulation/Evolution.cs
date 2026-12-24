using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Houses going up and down a level, by how pleasant the place is and by what reaches them. The rules are those of
    /// the model table.
    /// </summary>
    internal class Evolution(CityScene scene)
    {
        // Larger houses need more ground than a merged plot, which is not done yet.
        private const int LastSmallLevel = 9;
        private const int DaysOfGrace = 2;

        /// <summary>Lines of the section of texts about houses, for what keeps one from evolving.</summary>
        private enum Reason
        {
            Falling = 0, NoWater = 31, NoCarrier = 32, Unpleasant = 30, NoEntertainment = 33, NoFood = 39, FewFoods = 40, NoBazaar = 42,
            BazaarEmpty = 43, NoSchool = 44, NoPottery = 49, NoTemple = 50, NoDentist = 53, NoHealth = 54, NoLinen = 57, NoBeer = 59,
            Evolving = 61, NoSpace = 64, NoLuxuries = 68,
        }

        // From the reason to stay to the one for going down, for the same thing.
        private const int ToDevolve = -30;
        private const int FirstReason = 40;

        public void Update()
        {
            foreach (var house in scene.City.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray())
            {
                int change = Change(house);
                if (change < 0 && house.DaysDevolving < DaysOfGrace)
                {
                    house.DaysDevolving++;
                    continue;
                }
                house.DaysDevolving = 0;
                if (change != 0) SetLevel(house, house.Level + change);
            }
        }

        /// <summary>1 to go up a level, -1 to go down and 0 to stay.</summary>
        private int Change(Building house)
        {
            var model = scene.Models.House(house.Level);
            if (house.Level > 0 && (house.Desirability <= model.DevolvesAt || Missing(house, model) != null)) return -1;
            return house.Level < LastSmallLevel && house.Desirability >= model.EvolvesAt
                && Missing(house, scene.Models.House(house.Level + 1)) == null ? 1 : 0;
        }

        /// <summary>The first need of the level that the house does not have, or null.</summary>
        private static Reason? Missing(Building house, HouseModel model)
        {
            if (model.Water > 0 && house is { HasWell: false, Water: 0 }) return Reason.NoWater;
            if (model.Water > 1 && house.Water == 0) return Reason.NoCarrier;
            if (house.Entertainment < model.Entertainment) return Reason.NoEntertainment;
            if (model.Foods > 0 && house.BazaarAccess == 0) return Reason.NoBazaar;
            if (house.Foods < model.Foods) return house.Foods == 0 ? Reason.NoFood : Reason.FewFoods;
            if (house.Education < model.Education) return Reason.NoSchool;
            if (house.GoodStock(Building.Pottery) < model.Pottery) return Reason.NoPottery;
            if (house.Gods < model.Religion) return Reason.NoTemple;
            if (house.Dentist < model.Dentist) return Reason.NoDentist;
            if (house.Health < model.Health) return Reason.NoHealth;
            if (house.GoodStock(Building.Beer) < model.Beer) return Reason.NoBeer;
            if (house.Linen < model.Linen) return Reason.NoLinen;
            return house.Luxuries < model.Luxuries ? Reason.NoLuxuries : null;
        }

        /// <summary>Line of the section about houses that says what the house needs.</summary>
        public static int TextFor(Building house, BuildingModels models)
        {
            var model = models.House(house.Level);
            Reason reason;
            if (house.Level > 0 && house.Desirability <= model.DevolvesAt) reason = Reason.Falling;
            else if (house.Level > 0 && Missing(house, model) is { } lost) return FirstReason + (int)lost + ToDevolve;
            else if (Missing(house, models.House(house.Level + 1)) is { } missing) reason = missing;
            else if (house.Desirability < model.EvolvesAt) reason = Reason.Unpleasant;
            else reason = house.Level >= LastSmallLevel ? Reason.NoSpace : Reason.Evolving;
            return FirstReason + (int)reason;
        }

        private void SetLevel(Building house, int level)
        {
            house.Level = level;
            house.Type  = Building.FirstHouse + level;
            int capacity = scene.Models.CapacityOf(house);
            // Whoever does not fit in the smaller house leaves the city.
            if (house.Population > capacity)
            {
                scene.City.RemovePeople(house.Population - capacity, scene.Random);
                house.Population = capacity;
            }
            house.Room = capacity - house.Population;
            scene.ShowHouse(house);
        }
    }
}
