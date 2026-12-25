using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Checks if the enemies took the city.</summary>
    public static class Defeat
    {
        private const int EnemiesToSpare = 2, PartOfPeople = 4;

        /// <summary>
        /// Enemies in a city without people, or in one with less than a quarter of the people it once had and without
        /// enough soldiers to face them.
        /// </summary>
        public static bool IsLost(SavedCity city)
        {
            if (!Victory.HasGoals(city.Scenario)) return false;
            bool isEmpty = city.Population <= 0;
            if (!isEmpty && city.Population >= city.MostPeople / PartOfPeople) return false;

            int enemies = 0, soldiers = 0;
            foreach (var figure in city.Figures())
                if (Fighters.IsEnemy(figure.Type) || figure.Type is Fleets.Transport or Fleets.Warship) enemies++;
                else if (Army.IsSoldier(figure.Type)) soldiers++;
            return enemies > (isEmpty ? 0 : soldiers + EnemiesToSpare);
        }
    }
}
