using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The herds of animals, which are companies with no fort. Those of a standalone map come out of the places marked
    /// on it. Now and then a herd moves to another place, or back home, and the animals that died are replaced.
    /// </summary>
    internal class Herds(CityScene scene, Walking walking)
    {
        /// <summary>
        /// A kind of herd: how many animals it has, the only terrain where they live, or none for any firm ground, how
        /// many turns pass before another animal is born and before the herd moves, and how far it goes. Some are not born
        /// any more once the last of them is dead. Those that fly go over any ground, but always near their nest.
        /// </summary>
        private sealed record Kind(int Type, int Size, Terrain Home = default, int Birth = 0, int Rest = 0, int Reach = 0, bool EndsWithLast = false, bool IsAirborne = false);

        // In the order of the climates, with two kinds of beasts for each.
        private static readonly Kind[] Preys =
        [
            new(Hunting.Birds, 7, Birth: 4, Rest: 8, Reach: 5, IsAirborne: true), new(Hunting.Antelope, 7, Birth: 4, Rest: 8, Reach: 10), new(Hunting.Ostrich, 7, Birth: 4, Rest: 8, Reach: 8),
        ];
        private static readonly Kind[] Predators =
        [
            new(Beasts.Hippopotamus, 3, Terrain.Water, Birth: 16), new(Beasts.Asp, 6, Birth: 16, Rest: 30, Reach: 2),
            new(Beasts.Crocodile, 1, Terrain.Water, Birth: 32), new(Beasts.Lion, 4, Birth: 12, Rest: 18, Reach: 10, EndsWithLast: true),
            new(Beasts.Hyena, 7, Birth: 8, Rest: 16, Reach: 10, EndsWithLast: true), new(Beasts.Scorpion, 2, Birth: 20, Rest: 20, Reach: 7),
        ];

        /// <summary>The cells around the place of a herd where its animals go, in the order they are tried.</summary>
        private static readonly (int X, int Y)[] Spots =
            [(0, 0), (2, 1), (-1, -1), (1, 1), (1, 0), (-1, 1), (3, 1), (-2, -1), (0, 2), (-4, 0), (-1, 3), (0, 3), (1, 4), (4, 0), (2, 3), (-3, 2)];

        private static readonly int[] Turns = [5, 29]; // steps of the day
        private const int LongestWait = 25, WaitOfNewborn = 10, HomeShare = 8;
        private const FigureAction Deciding = (FigureAction)8, Unborn = (FigureAction)24;

        private const Terrain Closed = Terrain.Rock | Terrain.Building | Terrain.Garden | Terrain.Rubble | Terrain.Wall | Terrain.Gate | Terrain.Unmapped | Terrain.OpenSite | Terrain.Cliff;
        private const Terrain Rough = Terrain.Tree | Terrain.Water | Terrain.Road | Terrain.Floodplain | Terrain.Marsh | Terrain.Dune;

        private readonly SavedCity _city = scene.City;

        /// <summary>The herds of a map that has not been played yet.</summary>
        public static void Create(SavedCity city, Random random)
        {
            var scenario = city.Scenario;
            foreach (var place in scenario.PredatorPlaces) Create(city, Predators.ElementAtOrDefault(2 * scenario.Climate + scenario.PredatorKind), place, isOfBeasts: true, random);
            foreach (var place in scenario.PreyPlaces) Create(city, Preys.ElementAtOrDefault(scenario.Climate), place, isOfBeasts: false, random);
        }

        private static void Create(SavedCity city, Kind? kind, (int X, int Y) place, bool isOfBeasts, Random random)
        {
            if (kind == null || city.NewCompany(Company.FirstEnemy) is not { } herd) return;
            herd.CreateHerd(kind.Type, place, kind.Size, isOfBeasts);
            for (int i = 0; i < kind.Size; i++)
                if (FreeSpots(city, kind, place, i).Cast<(int, int)?>().FirstOrDefault() is { } spot) Bear(city, herd, kind, spot, i, random.Next(LongestWait));
        }

        private static void Bear(SavedCity city, Company herd, Kind kind, (int X, int Y) at, int number, int wait)
        {
            if (city.NewFigure() is not { } animal) return;
            (animal.Type, animal.Action, animal.Source, animal.Wait) = (kind.Type, Unborn, herd.Place, wait);
            (animal.Company, animal.PlaceInCompany) = (herd.Id, number);
            animal.Fine     = (at.X * Figure.CellLength, at.Y * Figure.CellLength);
            animal.IsHidden = true;
            city.MoveFigure(animal, at);
        }

        private static Kind? KindOf(int type) => Preys.Concat(Predators).FirstOrDefault(kind => kind.Type == type);

        /// <summary>An animal can be in the cell. Those of the water only live in it, and the others keep off the roads.</summary>
        private static bool CanBe(SavedCity city, Kind kind, (int X, int Y) at)
        {
            if (!city.Map.Contains(at.X, at.Y)) return false;
            var terrain = city.Map.TerrainAt(at.X, at.Y);
            return (terrain & Closed) == 0 && (kind.IsAirborne ? (terrain & Terrain.Water) == 0 : kind.Home == default ? (terrain & Rough) == 0 : (terrain & kind.Home) != 0);
        }

        private static IEnumerable<(int X, int Y)> SpotsFor(SavedCity city, Kind kind, (int X, int Y) around, int first) =>
            Enumerable.Range(first, Spots.Length).Select(i => Spots[i % Spots.Length]).Select(spot => (X: around.X + spot.X, Y: around.Y + spot.Y)).Where(at => CanBe(city, kind, at));

        private static IEnumerable<(int X, int Y)> FreeSpots(SavedCity city, Kind kind, (int X, int Y) around, int first) =>
            SpotsFor(city, kind, around, first).Where(at => !city.FiguresAt(at.X, at.Y).Any());

        /// <summary>Where the animals of the herd are. The nest of the birds is always the same.</summary>
        private static (int X, int Y) PlaceOf(Company herd) => KindOf(herd.SoldierType)!.IsAirborne ? herd.Home : herd.Place;

        /// <summary>Sends it to a free cell near its herd, from a random one on. False if there is none it can reach.</summary>
        public bool SendNearHerd(Figure animal) =>
            FreeSpots(_city, KindOf(animal.Type)!, animal.Source, scene.Random.Next(Spots.Length)).Any(spot => Send(animal, spot));

        /// <summary>False if it cannot reach the cell.</summary>
        public bool Send(Figure animal, (int X, int Y) to) => animal.Type == Hunting.Birds ? walking.Head(animal, to, IsOpenAir) : walking.Head(animal, to);

        /// <summary>Birds fly over water and trees, but not among rocks and buildings.</summary>
        private bool IsOpenAir(int x, int y) => _city.Map.Contains(x, y) && (_city.Map.TerrainAt(x, y) & Closed) == 0;

        public bool CanBe(int type, (int X, int Y) at) => CanBe(_city, KindOf(type)!, at);

        private IEnumerable<Company> All => _city.Herds.Where(herd => KindOf(herd.SoldierType) != null);
        // Game that was shot has its place in the herd until the hunter takes it away.
        private Figure[] AnimalsOf(Company herd) => _city.Figures().Where(f => f.Company == herd.Id && f.Type == herd.SoldierType && f.Action != Combat.Dying).ToArray();

        /// <summary>The animal belongs to a herd that replaces those it loses.</summary>
        public bool Has(Figure animal) => All.Any(herd => herd.Id == animal.Company && herd.SoldierType == animal.Type);

        /// <summary>Some files do not tell each animal where its herd is.</summary>
        public void Gather()
        {
            foreach (var herd in All)
                foreach (var each in AnimalsOf(herd))
                {
                    var animal = each;
                    animal.Source = PlaceOf(herd);
                }
        }

        public void Advance()
        {
            if (!Turns.Contains(_city.CurrentStep)) return;
            foreach (var each in All)
            {
                var herd    = each;
                var kind    = KindOf(herd.SoldierType)!;
                var animals = AnimalsOf(herd);
                bool isShort = animals.Length < kind.Size && (!kind.EndsWithLast || animals.Length > 0);
                if (isShort) Replace(herd, kind, animals.Length);
                // Beasts stay until there are enough of them again.
                if (!(isShort && herd.IsOfBeasts) && kind.Reach > 0 && ++herd.Idleness > kind.Rest && !animals.Any(IsScared)) Move(herd, kind, animals);
            }
        }

        private static bool IsScared(Figure animal) => Hunting.IsAnimal(animal.Type) && animal.Action is Hunting.Alert or Hunting.Running;

        private void Replace(Company herd, Kind kind, int animals)
        {
            if (++herd.Births <= (!herd.IsOfBeasts && TempleComplexes.GivesGame(_city) ? kind.Birth / 2 : kind.Birth)) return;
            herd.Births = 0;
            if (SpotsFor(_city, kind, herd.Home, scene.Random.Next(Spots.Length)).Cast<(int, int)?>().FirstOrDefault() is { } spot)
                Bear(_city, herd, kind, spot, animals, WaitOfNewborn);
        }

        private void Move(Company herd, Kind kind, Figure[] animals)
        {
            herd.Idleness = 0;
            if (animals.Length == 0) return;
            int half  = kind.Reach / 2, away = half + scene.Random.Next(half);
            bool isGoingHome = herd.Place != herd.Home && scene.Random.Next(HomeShare) == 0;
            var from  = herd.Place;
            (int X, int Y)? to = isGoingHome ? herd.Home : Ring(from, away).Where(at => CanBe(_city, kind, at) && scene.Pleasantness[at.X, at.Y] == 0 && IsReached(from, at))
                .Cast<(int, int)?>().FirstOrDefault();
            if (to is not { } place || isGoingHome && !IsReached(from, place)) return;
            herd.Place = place;
            foreach (var each in animals)
            {
                var animal = each;
                animal.Source = PlaceOf(herd);
                if (Hunting.IsAnimal(animal.Type) && !animal.IsHidden && animal.Action != Hunting.Dying && !(kind.IsAirborne && Hunting.IsFlying(animal))) (animal.Action, animal.Wait) = (Deciding, 0);
            }
        }

        private bool IsReached((int X, int Y) from, (int X, int Y) to) => Paths.Find(_city.Map, from, to, (x, y) => Paths.CanWalk(_city.Map, x, y)) != null;

        /// <summary>The cells at that distance, all around from the north corner.</summary>
        private static IEnumerable<(int X, int Y)> Ring((int X, int Y) center, int reach)
        {
            for (int i = -reach; i < reach; i++) yield return (center.X + i, center.Y - reach);
            for (int i = -reach; i < reach; i++) yield return (center.X + reach, center.Y + i);
            for (int i = reach; i > -reach; i--) yield return (center.X + i, center.Y + reach);
            for (int i = reach; i > -reach; i--) yield return (center.X - reach, center.Y + i);
        }
    }
}
