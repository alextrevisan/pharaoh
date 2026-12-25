using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How a mission ended.</summary>
    public sealed record MissionResult(int Mission, int Kingdom, int Population, int Funds, int Months, int Difficulty)
    {
        private const int PointsPerRating = 10;

        public int Culture { get; init; }
        public int Prosperity { get; init; }
        /// <summary>What the family takes to the next mission.</summary>
        public int Savings { get; init; }

        /// <summary>One result of the original is known, and this fits it: funds plus ten for each point of rating.</summary>
        public int Score => Funds + PointsPerRating * Kingdom;
    }

    /// <summary>Checks the goals of the mission.</summary>
    public static class Victory
    {
        internal static bool HasGoals(Scenario goals) => !goals.OpenPlay && goals is not { HousingCount: 0, Population: null };

        /// <summary>Every goal was met. Where monuments count, what the mission wants in the tombs must be there too.</summary>
        public static bool IsWon(SavedCity city)
        {
            var goals = city.Scenario;
            if (!HasGoals(goals)) return false;
            if (goals.Monument != null && !city.Provisions.AreComplete) return false;
            return city.Population >= (goals.Population ?? 0)
                && city.Culture >= (goals.Culture ?? 0) && city.Prosperity >= (goals.Prosperity ?? 0)
                && city.Monument >= (goals.Monument ?? 0) && city.Kingdom >= (goals.Kingdom ?? 0)
                && city.Buildings().Count(b => b is { IsHouse: true, Population: > 0 } && b.Level >= goals.HousingLevel) >= goals.HousingCount;
        }

        public static MissionResult ResultOf(SavedCity city) => new(city.File.Mission, city.Kingdom, city.Population,
            city.Funds, (city.CurrentYear - city.Scenario.StartYear) * 12 + city.CurrentMonth, city.LeastDifficulty) { Culture = city.Culture, Prosperity = city.Prosperity, Savings = city.Family.Savings };
    }
}
