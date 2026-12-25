using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// What the city has built for a god, and what it feels about it. The role is that of <see cref="Permissions"/>, and
    /// the kindness and the anger go up to 50.
    /// </summary>
    public readonly record struct GodStanding(int Role, int Complexes, int Temples, int Shrines, int MonthsSinceFestival, int Mood, int Kindness, int Anger);

    /// <summary>What the overseer of the temples tells.</summary>
    internal static class Worship
    {
        private const int FirstComplex = 65; // each one in several pieces, but a city has one at most
        private const int Serious = 4, Low = 40; // the anger that is worth a warning, and the mood that is worth watching
        // Lines of the section of texts about temples.
        private const int SomeWant = 9, MoreWant = 10, WantSecond = 11, WantThird = 12, TooEarly = 13, AllServed = 14;

        public static GodStanding[] Of(SavedCity city)
        {
            var built = city.Buildings().ToLookup(b => b.Type);
            return Enumerable.Range(0, BuildingCatalog.Gods).Select(god => new GodStanding(city.Permissions.RoleOf(god),
                built[FirstComplex + god].Any() ? 1 : 0, built[BuildingCatalog.FirstTemple + god].Count(), built[BuildingCatalog.FirstShrine + god].Count(),
                city.MonthsSinceFestival(god), city.DivineOf(Divine.Mood, god), city.DivineOf(Divine.Kindness, god), city.DivineOf(Divine.Anger, god))).ToArray();
        }

        /// <summary>The line about the angriest god, or else about how many gods the houses ask for to get better.</summary>
        public static int Advice(SavedCity city, BuildingModels models)
        {
            if (Unhappiest(city) is { } god && city.DivineOf(Divine.Anger, god) > Serious) return AllServed + 1 + god;

            const int most = 3;
            var wanting   = new int[most + 1];
            bool isServed = false;
            foreach (var house in city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                int needed = models.House(house.Level + 1).Religion;
                if (needed is <= 0 or > most) continue;
                if (house.Gods >= needed) isServed = true;
                else if (Evolution.AsksForTemple(house, models)) wanting[needed]++;
            }
            int wanted = 0;
            for (int gods = 1; gods <= most; gods++)
                if (wanting[gods] > wanting[wanted]) wanted = gods;
            return wanted switch
            {
                1 => isServed ? MoreWant : SomeWant,
                2 => WantSecond,
                3 => WantThird,
                _ => isServed ? AllServed : TooEarly,
            };
        }

        private static int? Unhappiest(SavedCity city)
        {
            var known = Enumerable.Range(0, BuildingCatalog.Gods).Where(god => city.Permissions.RoleOf(god) != 0).ToArray();
            var angry = known.Where(god => city.DivineOf(Divine.Anger, god) > 0).ToArray();
            if (angry.Length > 0) return angry.MaxBy(god => city.DivineOf(Divine.Anger, god));
            var gloomy = known.Where(god => city.DivineOf(Divine.Mood, god) < Low).ToArray();
            return gloomy.Length > 0 ? gloomy.MinBy(god => city.DivineOf(Divine.Mood, god)) : null;
        }
    }
}
