using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The houses of a level: how many there are, how many people live in them and how many more they have room for.</summary>
    public sealed record HousesOfLevel(int Level, int Houses, int People, int Room)
    {
        /// <summary>From the crude huts to the estates, with those that the city has none of. The plots that wait for the first people do not count.</summary>
        internal static IReadOnlyList<HousesOfLevel> Of(SavedCity city)
        {
            var houses = city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).ToLookup(b => Math.Clamp(b.Level, 0, Evolution.LastLevel));
            return Enumerable.Range(0, Evolution.LastLevel + 1)
                .Select(level => new HousesOfLevel(level, houses[level].Count(), houses[level].Sum(b => b.Population), houses[level].Sum(b => Math.Max(0, b.Room)))).ToArray();
        }
    }
}
