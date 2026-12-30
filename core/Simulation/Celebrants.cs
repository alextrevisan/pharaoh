using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Those who celebrate a festival: teachers, scribes of the noble houses, priests and performers leave their buildings for
    /// the festival square, and go from one side of it to another for a while.
    /// </summary>
    internal class Celebrants(CityScene scene, Walking walking)
    {
        public const int Celebrant = FigureType.Celebrant;
        public const FigureAction New = (FigureAction)8, Choosing = (FigureAction)9, Going = (FigureAction)10, There = (FigureAction)11;

        private const int ScribeImage = 10183, FirstNobleHouse = 24, PerSize = 10, Trips = 10, Side = 5, Middle = 2;

        // Where they come from, and how many of each hundred do. Those that a kind lacks come from the next one. The
        // pavilion counts twice, as in the original.
        private static readonly (int Share, int[] From)[] Kinds =
        [
            (15, [BuildingCatalog.ScribalSchool, BuildingCatalog.Library]),
            (20, [.. Enumerable.Range(FirstNobleHouse, 6)]),
            (30, [.. Enumerable.Range(BuildingCatalog.FirstTemple, 2 * BuildingCatalog.Gods)]),
            (35, [BuildingCatalog.Booth, BuildingCatalog.Bandstand, BuildingCatalog.Pavilion, BuildingCatalog.SenetHouse, BuildingCatalog.JugglerSchool,
                  BuildingCatalog.Conservatory, BuildingCatalog.Pavilion]),
        ];

        private readonly SavedCity _city = scene.City;

        /// <summary>What someone does when there is no festival.</summary>
        public static int RoleOf(Figure figure) => figure.Type == Celebrant ? figure.Resource : figure.Type;

        /// <summary>They leave for a festival of this size.</summary>
        public void Gather(int size)
        {
            var buildings = _city.Buildings().Where(b => b.InUse && (b.IsHouse ? b.Population > 0 : b.Workers > 0)).ToArray();
            var coming    = new int[Kinds.Length];
            int missing   = 0;
            for (int kind = 0; kind < Kinds.Length; kind++)
            {
                int wanted = missing + Kinds[kind].Share * size * PerSize / 100;
                coming[kind] = Math.Min(wanted, Kinds[kind].From.Sum(type => buildings.Count(b => b.Type == type)));
                missing      = wanted - coming[kind];
            }
            foreach (var building in buildings)
                for (int kind = 0; kind < Kinds.Length; kind++)
                    foreach (int _ in Kinds[kind].From.Where(type => type == building.Type))
                        if (coming[kind] > 0)
                        {
                            coming[kind]--;
                            Leave(building);
                        }
        }

        private void Leave(Building building)
        {
            if (!building.HasRoad || walking.Appear(Celebrant, building.Road, New) is not { } figure) return;
            var (role, image) = LookOf(building.Type);
            figure.Building = building.Id;
            figure.Resource = (byte)role;
            figure.Image    = image;
        }

        private static (int Role, int Image) LookOf(int type) => type switch
        {
            BuildingCatalog.Bandstand or BuildingCatalog.Conservatory => (Entertainment.Musician, Entertainment.MusicianImage),
            BuildingCatalog.Booth or BuildingCatalog.SenetHouse or BuildingCatalog.JugglerSchool => (Entertainment.Juggler, Entertainment.JugglerImage),
            BuildingCatalog.Pavilion or BuildingCatalog.DanceSchool   => (Entertainment.Dancer, Entertainment.DancerImage),
            BuildingCatalog.ScribalSchool or BuildingCatalog.Library  => (FigureType.Teacher, Services.TeacherImage),
            BuildingCatalog.Zoo                                       => (Entertainment.Zookeeper, Entertainment.ZookeeperImage),
            _ when BuildingCatalog.GodOf(type) is { } god             => (Services.Priest, Services.PriestImage(god)),
            _                                                         => (FigureType.Scribe, ScribeImage),
        };

        public void Move(Figure figure)
        {
            if (_city.Gods.Square is not { } square)
            {
                _city.FigureStore.Delete(figure);
                return;
            }
            switch (figure.Action)
            {
                case New:
                    figure.TripsLeft = Trips;
                    Go(figure, (square.X + Middle, square.Y + Middle), onRoads: true);
                    break;
                case Going:
                    if (walking.Walk(figure)) Walking.Animate(figure, LookOf(_city.Building(figure.Building).Type).Image);
                    else figure.Action = There;
                    break;
                case There:
                    if (--figure.TripsLeft > 0) figure.Action = Choosing;
                    else _city.FigureStore.Delete(figure);
                    break;
                default:
                    (int X, int Y) to;
                    do to = (square.X + scene.Random.Next(Side), square.Y + scene.Random.Next(Side));
                    while (to == figure.At);
                    Go(figure, to, onRoads: false);
                    break;
            }
        }

        private void Go(Figure figure, (int X, int Y) to, bool onRoads)
        {
            if (walking.Head(figure, to, (x, y) => Paths.CanWalk(scene.Map, x, y, onRoads) || !onRoads && IsSquare(x, y))) figure.Action = Going;
            else _city.FigureStore.Delete(figure);
        }

        private bool IsSquare(int x, int y) => _city.Building(_city.BuildingAt(x, y)).Type == BuildingCatalog.FestivalSquare;
    }
}
