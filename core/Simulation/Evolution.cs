using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Houses going up and down a level, by how pleasant the place is and by what reaches them. The rules are those of
    /// the model table.
    /// </summary>
    internal class Evolution(CityScene scene, HouseGrowth growth)
    {
        public const int LastLevel = 19;
        private const int DaysOfGrace = 2;

        /// <summary>Lines of the section of texts about houses, for what keeps one from evolving.</summary>
        private enum Reason
        {
            Falling = 0, NoWater = 31, NoCarrier = 32, Unpleasant = 30, NoEntertainment = 33, NoFood = 39, NoBazaar = 42,
            NoEducation = 44, NoLibrary = 45, NoSchool = 46, FewSchools = 47, NoMagistrate = 48, NoPottery = 49, NoTemple = 50,
            NoDentist = 53, NoHealth = 54, NoMortuary = 55, NoPhysician = 56, NoLinen = 57, NoBeer = 59, Best = 60, Evolving = 61, NoSpace = 64,
            NoLuxuries = 68, OnlyOneLuxury = 74, LostSecondLuxury = 70, LostLuxuries = 72,
        }

        // From the reason to stay to the one for going down, for the same thing.
        private const int ToDevolve = -30;
        private const int FirstReason = 40;

        public void Update()
        {
            int luxuries = scene.City.KindsOfLuxuries;
            foreach (var each in scene.City.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToArray())
            {
                var house = each;
                if (house is not { InUse: true, IsHouse: true, Population: > 0 }) continue; // a neighbour took its ground
                house.HasNoSpace = false;
                int change = Change(house, luxuries);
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
        private int Change(Building house, int luxuries)
        {
            var model = scene.Models.House(house.Level);
            if (house.Level > 0 && (house.Desirability <= model.DevolvesAt || Missing(house, model, luxuries) != null)) return -1;
            return house.Level < LastLevel && house.Desirability >= model.EvolvesAt
                && Missing(house, scene.Models.House(house.Level + 1), luxuries) == null ? 1 : 0;
        }

        /// <summary>The first need of the level that the house does not have, or null.</summary>
        private static Reason? Missing(Building house, HouseModel model, int luxuries)
        {
            if (model.Water > 0 && house is { HasWell: false, Water: 0 }) return Reason.NoWater;
            if (model.Water > 1 && house.Water == 0) return Reason.NoCarrier;
            if (house.Entertainment < model.Entertainment) return Reason.NoEntertainment + Shows(house, model.Entertainment);
            if (house.Foods < model.Foods) return Reason.NoFood + model.Foods - 1;
            if (house.Education < model.Education) return model.Education switch
            {
                1 => Reason.NoEducation,
                2 => house.School > 0 ? Reason.NoLibrary : house.Library > 0 ? Reason.NoSchool : Reason.NoEducation,
                _ => Reason.FewSchools,
            };
            if (house.Magistrate < model.Magistrate) return Reason.NoMagistrate;
            if (house.GoodStock(Building.Pottery) < Needed(house, model.Pottery)) return Reason.NoPottery;
            if (house.Gods < model.Religion) return Reason.NoTemple + model.Religion - 1;
            if (house.Dentist < model.Dentist) return Reason.NoDentist;
            if (house.Health < model.Health) return model.Health == 1 ? Reason.NoHealth : house.Physician > 0 ? Reason.NoMortuary : Reason.NoPhysician;
            if (model.Beer > 0 && house.GoodStock(Building.Beer) <= 0) return Reason.NoBeer;
            if (house.GoodStock(Building.Linen) < Needed(house, model.Linen)) return Reason.NoLinen;
            int jewels = Needed(house, model.Luxuries);
            if (house.GoodStock(Building.Luxuries) < jewels) return Reason.NoLuxuries;
            return jewels > 1 && luxuries < 2 ? Reason.OnlyOneLuxury : null;
        }

        /// <summary>The table is for the larger houses. A plot needs a quarter of it, but something.</summary>
        private static int Needed(Building house, int goods) => house.Size > 1 || goods == 0 ? goods : Math.Max(1, (goods + 2) / 4);

        /// <summary>Another god to worship is what the house needs to get better.</summary>
        public static bool AsksForTemple(Building house, BuildingModels models) =>
            Missing(house, models.House(house.Level + 1), luxuries: 0) is >= Reason.NoTemple and < Reason.NoDentist;

        /// <summary>The lines after the one about no entertainment are for having some, but not as much as needed.</summary>
        private static int Shows(Building house, int needed) => house.Entertainment == 0 ? 0 : needed switch { < 10 => 1, < 25 => 2, < 50 => 3, < 80 => 4, _ => 5 };

        /// <summary>Line of the section about houses that says what the house needs.</summary>
        public static int TextFor(Building house, BuildingModels models, int luxuries) => FirstReason + (int)ReasonOf(house, models, luxuries);

        /// <summary>What it lacks, as the reason to stay at its level even if it is about to go down.</summary>
        public static int NeedOf(Building house, BuildingModels models, int luxuries) => (int)ReasonOf(house, models, luxuries) is var need && need < -ToDevolve ? need - ToDevolve : need;

        /// <summary>It lacks something that its level needs, and goes down soon.</summary>
        public static bool IsLosing(Building house, BuildingModels models, int luxuries) =>
            ReasonOf(house, models, luxuries) is < Reason.Unpleasant or Reason.LostLuxuries or Reason.LostSecondLuxury;

        private static Reason ReasonOf(Building house, BuildingModels models, int luxuries)
        {
            var model = models.House(house.Level);
            if (house.Level > 0)
            {
                if (house.Desirability <= model.DevolvesAt) return Reason.Falling;
                if (Missing(house, model, luxuries) is { } lost)
                    return lost switch
                    {
                        Reason.NoLuxuries    => Reason.LostLuxuries,
                        Reason.OnlyOneLuxury => Reason.LostSecondLuxury,
                        _                    => lost + ToDevolve,
                    };
            }
            if (house.Level >= LastLevel) return Reason.Best;
            if (house.Desirability < model.EvolvesAt) return Reason.Unpleasant;
            if (Missing(house, models.House(house.Level + 1), luxuries) is { } missing) return missing;
            return house.HasNoSpace ? Reason.NoSpace : Reason.Evolving;
        }

        /// <summary>What the panel of the house says about it. A bad neighbour is told by its name.</summary>
        public static IReadOnlyList<ReportLine> Explain(CityScene scene, Building house)
        {
            const int houses = 127, buildings = 28, neighbour = 102, isHarmful = 103, reach = 6;
            int text = TextFor(house, scene.Models, scene.City.KindsOfLuxuries);
            // Without food, it matters whether there is anywhere to buy it.
            if (text is FirstReason + (int)Reason.NoFood or FirstReason + (int)Reason.NoFood + ToDevolve && !scene.City.Buildings().Any(b => b.Type == BuildingCatalog.Bazaar))
                text += Reason.NoBazaar - Reason.NoFood;
            if (text is not (FirstReason + (int)Reason.Unpleasant or FirstReason + (int)Reason.Falling)) return [new ReportLine(new GameTextLine(houses, text))];
            var worst = scene.City.Buildings()
                .Where(b => !b.IsHouse && b.Id != house.Id && scene.Models[b.Type].Desirability.Value < 0
                    && Math.Max(Math.Abs(b.X - house.X), Math.Abs(b.Y - house.Y)) <= Math.Min(reach, scene.Models[b.Type].Desirability.Range + b.Size - 1))
                .OrderBy(b => scene.Models[b.Type].Desirability.Value).Select(b => (int?)b.Type).FirstOrDefault();
            return worst is not { } type ? [new ReportLine(new GameTextLine(houses, text))]
                : [new ReportLine(new GameTextLine(houses, text)), new ReportLine(new GameTextLine(houses, neighbour), new GameTextLine(buildings, type), ")", new GameTextLine(houses, isHarmful))];
        }

        private void SetLevel(Building house, int level)
        {
            int size = HouseGrowth.SizeOf(level), before = HouseGrowth.SizeOf(house.Level);
            if (size > before && !growth.Expand(house, level)) return;
            if (size < before) growth.Shrink(house, level);

            HouseGrowth.SetLevel(house, level);
            int capacity = scene.Models.CapacityOf(house);
            // Whoever does not fit in the smaller house leaves it the next time that the houses are looked at.
            house.Room = capacity - house.Population;
            scene.ShowHouse(house);
        }
    }
}
