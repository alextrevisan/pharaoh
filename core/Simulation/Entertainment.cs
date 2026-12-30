using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Performers leave their school for a stage, which has a show for some days after each one arrives. During the show
    /// others walk from the stage past the houses, as the services do.
    /// </summary>
    internal class Entertainment(CityScene scene, Walking walking)
    {
        public const int Juggler = FigureType.Juggler, JugglerImage = 7488, Musician = FigureType.Musician, MusicianImage = 9767, Dancer = FigureType.Dancer, DancerImage = 7384, Player = FigureType.SenetPlayer, PlayerImage = 22366, Zookeeper = FigureType.Zookeeper, ZookeeperImage = 21960;

        /// <summary>Walking from the stage past the houses.</summary>
        public const FigureAction Performing = (FigureAction)12;
        private const FigureAction ToStage = (FigureAction)10;
        private const byte DaysOfShow = 32;
        private const int Reach = 2;

        /// <summary>Those who learn in a school and perform on some kinds of stages.</summary>
        private sealed record Performer(int School, int Figure, int Image, Pace Pace, params int[] Stages);

        private static readonly Dictionary<int, Performer> Performers = new Performer[]
        {
            new(BuildingCatalog.JugglerSchool, Juggler, JugglerImage, Pace.Healer, BuildingCatalog.Booth, BuildingCatalog.Bandstand, BuildingCatalog.Pavilion),
            new(BuildingCatalog.Conservatory, Musician, MusicianImage, Pace.Healer, BuildingCatalog.Bandstand, BuildingCatalog.Pavilion),
            new(BuildingCatalog.DanceSchool, Dancer, DancerImage, Pace.Dancer, BuildingCatalog.Pavilion),
        }.ToDictionary(performer => performer.School);

        // How many people each place is enough for, by what is seen there.
        private static readonly Dictionary<int, (int People, int[] Buildings)> Places = new()
        {
            [Juggler]  = (400, [BuildingCatalog.Booth, BuildingCatalog.Bandstand, BuildingCatalog.Pavilion]),
            [Musician] = (700, [BuildingCatalog.Bandstand, BuildingCatalog.Pavilion]),
            [Dancer]   = (1200, [BuildingCatalog.Pavilion]),
            [Player]   = (5000, [BuildingCatalog.SenetHouse]),
            [Zookeeper] = (7500, [BuildingCatalog.Zoo]),
        };
        private const int Kinds = 25; // from the sum of the percentages to the points of a house

        private const int ByJugglers = 10, ByMusicians = 20, ByDancers = 30, ByPlayers = 40, ByZookeepers = 40, Most = 100;

        private readonly SavedCity _city = scene.City;

        public static bool IsPerformer(int type) => type is Juggler or Musician or Dancer;
        public static bool IsGoing(Figure figure) => IsPerformer(figure.Type) && figure.Action == ToStage;

        /// <summary>Makes the stages of a venue that has just been put on the map.</summary>
        public void Build((int Type, int X, int Y) venue)
        {
            var pieces = Venues.Plan(venue.Type, (x, y) => (scene.Map.TerrainAt(venue.X + x, venue.Y + y) & Terrain.Road) != 0) ?? Venues.Usual(venue.Type);
            var stages = new List<Building>();
            foreach (var piece in pieces.Where(piece => piece.Stage != 0))
            {
                if (_city.BuildingStore.New() is not { } stage) break;
                stage.Create(piece.Stage, venue.X + piece.X, venue.Y + piece.Y, piece.Size, scene.Map);
                if (stages.Count > 0)
                {
                    var last = stages[^1];
                    (stage.Previous, last.Next) = (last.Id, stage.Id);
                }
                stage.VenueCell = scene.Map.GridCell(venue.X, venue.Y);
                stages.Add(stage);
            }
            if (stages.Count == 0) return;
            var main = stages[0];
            main.IsMainStage = true;
            // The floor belongs to the first stage.
            foreach (var at in Venues.CellsOf(venue.Type)) _city.BuildingStore.SetAt(venue.X + at.X, venue.Y + at.Y, main.Id);
            foreach (var stage in stages)
                for (int i = 0; i < stage.Size * stage.Size; i++) _city.BuildingStore.SetAt(stage.X + i % stage.Size, stage.Y + i / stage.Size, stage.Id);
        }

        /// <summary>
        /// Notes where the festival square and the booths of a city saved without it are: the original draws them again from that,
        /// and leaves them black if it is missing.
        /// </summary>
        public void Locate()
        {
            foreach (var each in _city.Buildings().Where(b => b.InUse && b.VenueCell == 0 && b.Type is BuildingCatalog.Booth or BuildingCatalog.FestivalSquare))
            {
                var stage = each;
                int left  = _city.BuildingAt(stage.X - 1, stage.Y) == stage.Id ? 1 : 0, above = _city.BuildingAt(stage.X, stage.Y - 1) == stage.Id ? 1 : 0;
                Locate(stage, stage.X - left, stage.Y - above);
            }
        }

        public void Locate(Building stage, int x, int y)
        {
            stage.VenueCell   = scene.Map.GridCell(x, y);
            stage.IsMainStage = true;
        }

        public static bool HasShow(Building stage, int performer) => DaysOf(stage, performer) > 0;

        private static byte DaysOf(Building stage, int performer) => performer switch
        {
            Juggler  => stage.DaysOfJugglers,
            Musician => stage.DaysOfMusic,
            _        => stage.DaysOfDance,
        };

        private static bool Performs(Performer kind, Building stage) => stage is { InUse: true, IsFirstStage: true } && kind.Stages.Contains(stage.Type);

        /// <summary>The next performer goes to the closest stage without a show of its kind or, if all have one, to the closest one. The
        /// school does not wait for the one before to get there.</summary>
        public void Send(Building school)
        {
            if (!Performers.TryGetValue(school.Type, out var kind)) return;
            if (kind.Pace.DaysFor(school.Workers * 100 / scene.Models[school.Type].Employees) is not { } days) return;
            if (++school.DaysSinceWalker <= days) return;
            school.DaysSinceWalker = 0;

            var stages = _city.Buildings().Where(b => Performs(kind, b) && b.Workers > 0).ToArray();
            if ((scene.Nearest(school.Road, stages.Where(b => !HasShow(b, kind.Figure))) ?? scene.Nearest(school.Road, stages)) is not { } stage) return;
            if (walking.Appear(kind.Figure, school.Road, ToStage) is not { } performer) return;
            if (!walking.Head(performer, stage.Road, onRoads: true))
            {
                _city.FigureStore.Delete(performer);
                return;
            }
            performer.Building = school.Id;
            performer.Target   = stage.Id;
            performer.Image    = kind.Image;
            school.Walker      = performer.Id;
        }

        public void Move(Figure performer)
        {
            var school = _city.Building(performer.Building);
            bool lost  = !school.InUse || !Performers.ContainsKey(school.Type);
            if (!lost && Walking.IsAtCrossing(performer)) Entertain(performer, school);
            if (!lost && walking.Walk(performer))
            {
                Walking.Animate(performer, Performers[school.Type].Image);
                return;
            }
            if (!lost)
            {
                if (school.Walker == performer.Id) school.Walker = 0;
                var stage = _city.Building(performer.Target);
                if (Performs(Performers[school.Type], stage))
                {
                    if (performer.Type == Juggler) stage.DaysOfJugglers = DaysOfShow;
                    else if (performer.Type == Musician) stage.DaysOfMusic = DaysOfShow;
                    else stage.DaysOfDance = DaysOfShow;
                    CountShows(stage);
                }
            }
            _city.FigureStore.Delete(performer);
        }

        /// <summary>The houses on the way to the stage enjoy it as much as those on the walks of the stage.</summary>
        private void Entertain(Figure performer, Building school)
        {
            foreach (var (found, cells) in scene.CellsAround(performer.At, Reach).Where(found => found.Building is { IsHouse: true, Population: > 0 }))
            {
                var house = found;
                school.Find(cells);
                if (performer.Type == Juggler) house.Jugglers = Services.Full;
                else if (performer.Type == Musician) house.Musicians = Services.Full;
                else house.Dancers = Services.Full;
            }
        }

        private static void CountShows(Building stage) =>
            stage.Shows = (byte)((stage.DaysOfJugglers > 0 ? 1 : 0) + (stage.DaysOfMusic > 0 ? 1 : 0) + (stage.DaysOfDance > 0 ? 1 : 0));

        /// <summary>How many people each place where a performer is seen is enough for.</summary>
        public static int PeoplePerPlace(int performer) => Places[performer].People;

        /// <summary>The performer is seen in this building, and it is not just another stage of a venue.</summary>
        public static bool IsPlaceOf(Building building, int performer) =>
            Places[performer].Buildings.Contains(building.Type) && (building.IsFirstStage || !Venues.Has(building.Type));

        public static int OpenPlaces(SavedCity city, int performer) => city.Buildings().Count(b => IsPlaceOf(b, performer) && b.Workers > 0);

        /// <summary>The percentage of the people that the places where a performer is seen are enough for.</summary>
        public static int CoverageOf(SavedCity city, int performer)
        {
            if (city.Population <= 0) return 0;
            return (int)Math.Min(Most, OpenPlaces(city, performer) * PeoplePerPlace(performer) * 100L / city.Population);
        }

        /// <summary>A day less of each show, and what the houses think of the entertainment they get.</summary>
        public void Update()
        {
            int points = Places.Keys.Sum(performer => CoverageOf(_city, performer)) / Kinds;
            foreach (var found in _city.Buildings().ToArray())
            {
                var building = found;
                if (building.IsHouse)
                    building.Entertainment = (byte)Math.Min(Most, points + (building.Jugglers > 0 ? ByJugglers : 0) + (building.Musicians > 0 ? ByMusicians : 0)
                        + (building.Dancers > 0 ? ByDancers : 0) + (building.Players > 0 ? ByPlayers : 0) + (building.Zookeeper > 0 ? ByZookeepers : 0));
                else if (building.IsFirstStage)
                {
                    if (building.DaysOfJugglers > 0) building.DaysOfJugglers--;
                    if (building.DaysOfMusic > 0) building.DaysOfMusic--;
                    if (building.DaysOfDance > 0) building.DaysOfDance--;
                    CountShows(building);
                }
            }
        }
    }
}
