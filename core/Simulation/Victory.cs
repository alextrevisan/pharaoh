using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How a mission ended.</summary>
    public sealed record MissionResult(int Mission, int Kingdom, int Population, int Funds, int Months, int Difficulty)
    {
        private const int PointsPerRating = 10;

        /// <summary>One result of the original is known, and this fits it: funds plus ten for each point of rating.</summary>
        public int Score => Funds + PointsPerRating * Kingdom;
    }

    /// <summary>Checks the goals of the mission.</summary>
    public static class Victory
    {
        private const int StartingKingdom = 50;

        /// <summary>
        /// Every goal was met. A mission that asks for a rating cannot be won yet, because the city has none.
        /// </summary>
        public static bool IsWon(SavedCity city)
        {
            var goals = city.Scenario;
            if (goals.OpenPlay || goals is { HousingCount: 0, Population: null }) return false;
            if (goals.Culture != null || goals.Prosperity != null || goals.Monument != null || goals.Kingdom > StartingKingdom) return false;
            return city.Population >= (goals.Population ?? 0)
                && city.Buildings().Count(b => b is { IsHouse: true, Population: > 0 } && b.Level >= goals.HousingLevel) >= goals.HousingCount;
        }

        public static MissionResult ResultOf(SavedCity city, int difficulty) => new(city.File.Mission, StartingKingdom, city.Population,
            city.Funds, (city.CurrentYear - city.Scenario.StartYear) * 12 + city.CurrentMonth, difficulty);
    }
}
