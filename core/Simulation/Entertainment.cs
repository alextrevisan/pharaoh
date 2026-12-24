using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Performers leave their school for a stage, which has a show for some days after each one arrives. During the show
    /// others walk from the stage past the houses, as the services do.
    /// </summary>
    internal class Entertainment(CityScene scene, Walking walking)
    {
        public const int Juggler = 15, JugglerImage = 7488, Musician = 16, MusicianImage = 9767;

        private const FigureAction ToStage = (FigureAction)10;
        private const byte DaysOfShow = 32;

        /// <summary>Those who learn in a school and perform on a kind of stage.</summary>
        private sealed record Performer(int School, int Figure, int Image, params int[] Stages);

        private static readonly Dictionary<int, Performer> Performers = new Performer[]
        {
            new(BuildingCatalog.JugglerSchool, Juggler, JugglerImage, BuildingCatalog.Booth, BuildingCatalog.Bandstand),
            new(BuildingCatalog.Conservatory, Musician, MusicianImage, BuildingCatalog.Bandstand),
        }.ToDictionary(performer => performer.School);

        // How many people each stage is enough for, all kinds counting the same.
        private static readonly (int Building, int People)[] Places = [(BuildingCatalog.Booth, 400), (33, 1200), (BuildingCatalog.Bandstand, 350), (32, 5000)];
        private const int Kinds = 25; // from the sum of the percentages to the points of a house

        private const int ByJugglers = 10, ByMusicians = 20, ByDancers = 30, Most = 100;

        private readonly SavedCity _city = scene.City;

        public static bool IsGoing(Figure figure) => figure.Type is Juggler or Musician && figure.Action == ToStage;

        /// <summary>Makes the stages of the venue drawn over this cell.</summary>
        public void Build(int x, int y)
        {
            if (Venues.Find(scene.Map, x, y) is not { } venue) return;
            var cells  = Venues.CellsOf(venue.Type);
            var stages = new List<Building>();
            foreach (var cell in cells.Where(cell => cell.Stage != 0))
            {
                if (_city.NewBuilding() is not { } stage) break;
                stage.Create(cell.Stage, venue.X + cell.X, venue.Y + cell.Y, 1, scene.Map);
                if (stages.Count > 0)
                {
                    var last = stages[^1];
                    (stage.Previous, last.Next) = (last.Id, stage.Id);
                }
                if (cells.Length > 4) stage.VenueCell = scene.Map.GridCell(venue.X, venue.Y);
                stages.Add(stage);
                _city.SetBuildingAt(stage.X, stage.Y, stage.Id);
            }
            if (stages.Count == 0) return;
            var main = stages[0];
            if (stages.Count > 1) main.IsMainStage = true;
            // The floor belongs to the first stage.
            foreach (var cell in cells.Where(cell => cell.Stage == 0)) _city.SetBuildingAt(venue.X + cell.X, venue.Y + cell.Y, main.Id);
        }

        public static bool HasShow(Building stage, int performer) => (performer == Juggler ? stage.DaysOfJugglers : stage.DaysOfMusic) > 0;

        private static bool Performs(Performer kind, Building stage) => stage is { InUse: true, IsFirstStage: true } && kind.Stages.Contains(stage.Type);

        public void Send(Building school)
        {
            if (!Performers.TryGetValue(school.Type, out var kind) || school.Walker != 0) return;
            if (Services.DaysBetween(school.Workers * 100 / scene.Models[school.Type].Employees) is not { } days) return;
            if (++school.DaysSinceWalker <= days) return;
            school.DaysSinceWalker = 0;

            var stages = _city.Buildings().Where(b => Performs(kind, b) && b.HasRoad)
                .OrderBy(b => kind.Figure == Juggler ? b.DaysOfJugglers : b.DaysOfMusic).ToArray();
            if (stages.Length == 0 || walking.Appear(kind.Figure, school.Road, ToStage) is not { } performer) return;
            foreach (var stage in stages)
            {
                if (!walking.Head(performer, stage.Road, onRoads: true)) continue;
                performer.Building = school.Id;
                performer.Target   = stage.Id;
                performer.Image    = kind.Image;
                school.Walker      = performer.Id;
                return;
            }
            _city.DeleteFigure(performer);
        }

        public void Move(Figure performer)
        {
            var school = _city.Building(performer.Building);
            bool lost  = !school.InUse || school.Walker != performer.Id || !Performers.ContainsKey(school.Type);
            if (!lost && walking.Walk(performer))
            {
                Walking.Animate(performer, Performers[school.Type].Image);
                return;
            }
            if (!lost)
            {
                school.Walker = 0;
                var stage = _city.Building(performer.Target);
                if (Performs(Performers[school.Type], stage))
                {
                    if (performer.Type == Juggler) stage.DaysOfJugglers = DaysOfShow;
                    else stage.DaysOfMusic = DaysOfShow;
                    CountShows(stage);
                }
            }
            _city.DeleteFigure(performer);
        }

        private static void CountShows(Building stage) =>
            stage.Shows = (byte)((stage.DaysOfJugglers > 0 ? 1 : 0) + (stage.DaysOfMusic > 0 ? 1 : 0));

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
                else if (building.IsFirstStage)
                {
                    if (building.DaysOfJugglers > 0) building.DaysOfJugglers--;
                    if (building.DaysOfMusic > 0) building.DaysOfMusic--;
                    CountShows(building);
                }
            }
        }
    }
}
