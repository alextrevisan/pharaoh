using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Jugglers leave their school for a booth, which has a show for some days after each one arrives. During the show
    /// others walk from the booth past the houses, as the services do.
    /// </summary>
    internal class Entertainment(CityScene scene, Walking walking)
    {
        public const int Juggler = 15, JugglerImage = 7488;

        private const FigureAction ToBooth = (FigureAction)10;
        private const byte DaysOfShow = 32;

        // How many people each kind of place is enough for, all counting the same.
        private static readonly (int Building, int People)[] Places = [(BuildingCatalog.Booth, 400), (33, 1200), (30, 350), (32, 5000)];
        private const int Kinds = 25; // from the sum of the percentages to the points of a house

        private const int ByJugglers = 10, ByMusicians = 20, ByDancers = 30, Most = 100;

        private readonly SavedCity _city = scene.City;

        public static bool IsGoing(Figure figure) => figure.Type == Juggler && figure.Action == ToBooth;

        public void Send(Building school)
        {
            if (school.Type != BuildingCatalog.JugglerSchool || school.Walker != 0) return;
            if (Services.DaysBetween(school.Workers * 100 / scene.Models[school.Type].Employees) is not { } days) return;
            if (++school.DaysSinceWalker <= days) return;
            school.DaysSinceWalker = 0;

            var booths = _city.Buildings().Where(b => b.Type == BuildingCatalog.Booth && b.HasRoad).OrderBy(b => b.DaysOfShow).ToArray();
            if (booths.Length == 0 || walking.Appear(Juggler, school.Road, ToBooth) is not { } juggler) return;
            foreach (var booth in booths)
            {
                if (!walking.Head(juggler, booth.Road, onRoads: true)) continue;
                juggler.Building = school.Id;
                juggler.Target   = booth.Id;
                juggler.Image    = JugglerImage;
                school.Walker    = juggler.Id;
                return;
            }
            _city.DeleteFigure(juggler);
        }

        public void Move(Figure juggler)
        {
            var school = _city.Building(juggler.Building);
            bool lost  = !school.InUse || school.Walker != juggler.Id;
            if (!lost && walking.Walk(juggler))
            {
                Walking.Animate(juggler, JugglerImage);
                return;
            }
            if (!lost)
            {
                school.Walker = 0;
                var booth = _city.Building(juggler.Target);
                if (booth is { InUse: true, Type: BuildingCatalog.Booth }) (booth.Shows, booth.DaysOfShow) = (1, DaysOfShow);
            }
            _city.DeleteFigure(juggler);
        }

        /// <summary>A day less of each show, and what the houses think of the entertainment they get.</summary>
        public void Update()
        {
            int points = 0;
            var buildings = _city.Buildings().ToArray();
            if (_city.Population > 0)
                foreach (var (type, people) in Places)
                    points += (int)Math.Min(100, buildings.Count(b => b.Type == type) * people * 100L / _city.Population);

            foreach (var found in buildings)
            {
                var building = found;
                if (building.IsHouse)
                    building.Entertainment = (byte)Math.Min(Most, points / Kinds + (building.Jugglers > 0 ? ByJugglers : 0)
                        + (building.Musicians > 0 ? ByMusicians : 0) + (building.Dancers > 0 ? ByDancers : 0));
                else if (building is { Type: BuildingCatalog.Booth, DaysOfShow: > 0 } && --building.DaysOfShow == 0) building.Shows = 0;
            }
        }
    }
}
