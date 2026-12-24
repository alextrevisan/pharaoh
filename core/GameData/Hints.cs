using System.Linq;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>What the tutorial missions suggest doing, as lines of the text section about victory.</summary>
    public static class Hints
    {
        private const int Firehouses = 17, Architects = 18, Granary = 19, Bazaar = 20, Booths = 22, Temples = 23, Beautify = 26, Pottery = 27,
            Bricks = 29, School = 30, Mastaba = 32;

        // The first hint of each tutorial mission. The other missions have none.
        private static readonly int[] Firsts = [21, 24, 28, 33, 31];

        public static int? First(int mission) => mission >= 0 && mission < Firsts.Length ? Firsts[mission] : null;

        /// <summary>The hint for the city as it is now, or null.</summary>
        public static int? For(SavedCity city)
        {
            var lessons = city.Permissions;
            if (lessons.IsSecondMission)
                return lessons.WasGiven(Lesson.Entertainment) ? Booths : lessons.WasGiven(Lesson.Gods) ? Temples : First(1);
            if (lessons.IsThirdMission)
                return lessons.WasGiven(Lesson.Beautification) ? Beautify : lessons.WasGiven(Lesson.Industry) ? Pottery : First(2);
            if (lessons.IsFifthMission)
                return lessons.WasGiven(Lesson.Monuments) ? Mastaba : lessons.WasGiven(Lesson.Trade) ? Bricks : lessons.WasGiven(Lesson.Education) ? School : First(4);
            if (city.Scenario.OpenPlay || !lessons.IsFirstMission) return First(city.File.Mission);
            if (lessons.WasGiven(Lesson.Collapse) && !Has(BuildingCatalog.Architect)) return Architects;
            if (lessons.WasGiven(Lesson.Water)) return Bazaar;
            if (lessons.WasGiven(Lesson.Food)) return Granary;
            return lessons.WasGiven(Lesson.Fire) && !Has(BuildingCatalog.Firehouse) ? Firehouses : First(0);

            bool Has(int type) => city.Buildings().Any(b => b.Type == type);
        }
    }
}
