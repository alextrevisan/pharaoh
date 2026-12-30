using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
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
                && city.Ratings.Culture >= (goals.Culture ?? 0) && city.Ratings.Prosperity >= (goals.Prosperity ?? 0)
                && city.Ratings.Monument >= (goals.Monument ?? 0) && city.Ratings.Kingdom >= (goals.Kingdom ?? 0)
                && city.Buildings().Count(b => b is { IsHouse: true, Population: > 0 } && b.Level >= goals.HousingLevel) >= goals.HousingCount;
        }

        public static MissionResult ResultOf(SavedCity city) => new(city.File.Mission, city.Ratings.Kingdom, city.Population,
            city.Funds, (city.CurrentYear - city.Scenario.StartYear) * 12 + city.CurrentMonth, city.LeastDifficulty) { Culture = city.Ratings.Culture, Prosperity = city.Ratings.Prosperity, Savings = city.Family.Savings };
    }
}
