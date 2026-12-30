using System;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The maps outside of the campaign, which say where there are animals but have none yet.</summary>
    public static class StandaloneMap
    {
        /// <summary>Start of a map with its herds, or null if it cannot be read. What it lacks comes from the first campaign mission.</summary>
        public static SavedCity? Start(string mapPath, string campaignPath, int difficulty)
        {
            if (SavedCity.StartMap(mapPath, campaignPath, difficulty) is not { } city) return null;
            Herds.Create(city, new Random());
            return city;
        }
    }
}
