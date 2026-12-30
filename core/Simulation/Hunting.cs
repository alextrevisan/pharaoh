using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Hunters of the lodges. They go after the closest animal, throw a spear at the place where it is, and bring its meat
    /// home if it was still there when the spear came down. Each of them leaves the lodge for a single hunt.
    /// </summary>
    internal class Hunting(CityScene scene, Walking walking, Herds herds)
    {
        public const int Hunter = FigureType.Hunter, Spear = FigureType.HunterSpear;

        /// <summary>A hunter threw a spear.</summary>
        public event Action<Figure>? Shot;
        /// <summary>A spear hit this animal.</summary>
        public event Action<Figure>? Hit;

        internal const FigureAction Carrying = (FigureAction)12, Shooting = (FigureAction)15;
        internal const FigureAction Choosing = (FigureAction)8, Chasing = (FigureAction)9, Fetching = (FigureAction)11, GoingHome = (FigureAction)13;
        private const FigureAction PickingUp = (FigureAction)10, Leaving = (FigureAction)14;
        internal const FigureAction Dying = (FigureAction)12;
        private const FigureAction Reborn = (FigureAction)24, Idle = (FigureAction)18;

        internal const int Birds = FigureType.Birds, Ostrich = FigureType.Ostrich, Antelope = FigureType.Antelope;
        private const int Hunters = 3, ShotReach = 2;
        private const int MeatPerAnimal = 100, FullLodge = 500;
        private const int ThrowTime = 9, LongestShot = 300, PickUpTime = 18, RetryTime = 20, LongestDelay = 32, BodyTime = 500;
        // They only look for another animal if the way they are on has no more cells than this: at first, near the prey, and on the way home.
        private const int AnyWay = 1000, ShortWay = 6, WayHome = 100;
        private const int MostPreys = 30; // that they choose from
        private const int SpearSteps = 3, LongestFlight = 104, SpearFrames = 5;
        private const int RebornTime = 90; // of those without a herd
        private const int WalkImage = 3339, ShootImage = 3435, CarryImage = 3875, HumidSpearImage = 3731;

        private readonly SavedCity _city = scene.City;
        private bool IsHumid => scene.Map.Climate == 0; // where they hunt birds

        public void Send(Building lodge)
        {
            if (lodge.Type != BuildingCatalog.HuntingLodge) return;
            int staff = lodge.Workers * 100 / scene.Models[lodge.Type].Employees;
            int team  = Math.Min((FullLodge - lodge.Goods) / MeatPerAnimal, staff >= 100 ? Hunters : staff >= 75 ? 2 : staff >= 25 ? 1 : 0);
            while (lodge.Team < team && Leave(lodge)) { }
        }

        private bool Leave(Building lodge)
        {
            if (walking.Appear(Hunter, lodge.Road, Leaving) is not { } hunter) return false;
            hunter.Building = lodge.Id;
            hunter.Image    = WalkImage;
            hunter.IsHidden = true;
            hunter.Wait     = scene.Random.Next(LongestDelay);
            lodge.Team++;
            return true;
        }

        public void Move(Figure hunter)
        {
            var lodge = _city.Building(hunter.Building);
            if (!lodge.InUse || lodge.Type != BuildingCatalog.HuntingLodge)
            {
                _city.FigureStore.Delete(hunter);
                return;
            }
            hunter.Frame = (byte)((hunter.Frame + 1) % Walking.Frames);
            bool looksAround = hunter.Frame == 0; // once in each turn of the images
            switch (hunter.Action)
            {
                case Leaving:
                    if (--hunter.Wait > 0) return;
                    (hunter.Action, hunter.Frame, hunter.IsHidden) = (Choosing, 0, false);
                    return;
                case Choosing:
                    Show(hunter, WalkImage);
                    if (--hunter.Wait > 0) return;
                    if (Find(hunter, AnyWay) is { } first) Chase(hunter, first);
                    else if (hunter.At == lodge.Road) _city.FigureStore.Delete(hunter);
                    else GoTo(hunter, lodge.Road, GoingHome);
                    return;
                case Chasing:
                {
                    if (Advance(hunter, WalkImage) is not { } isThere || !looksAround && !isThere) return;
                    if (Find(hunter, ShortWay) is { } prey) Approach(hunter, prey);
                    else if (isThere) GoTo(hunter, lodge.Road, GoingHome);
                    return;
                }
                case Shooting:
                    hunter.Image = ShootImage + hunter.FightSide + Directions * (hunter.Wait < Walking.Frames ? hunter.Wait : 0);
                    if (hunter.Wait == ThrowTime) Throw(hunter);
                    if (++hunter.Wait > LongestShot) hunter.Action = Choosing;
                    return;
                case Fetching:
                    if (Advance(hunter, WalkImage) != true) return;
                    if (hunter.Target > 0 && _city.Figure(hunter.Target) is { InUse: true, Action: Dying } body && IsAnimal(body.Type) && body.At == hunter.At)
                    {
                        TakeAway(body);
                        (hunter.Action, hunter.Wait) = (PickingUp, 0);
                    }
                    else (hunter.Action, hunter.Wait) = (Choosing, RetryTime);
                    hunter.Target = 0;
                    return;
                case PickingUp: // birds are light, and the others take a while to load
                    if (++hunter.Wait > (IsHumid ? 0 : PickUpTime)) GoTo(hunter, lodge.Road, Carrying);
                    return;
                case Carrying:
                    if (Advance(hunter, CarryImage) != true) return;
                    lodge.Goods += MeatPerAnimal;
                    _city.FigureStore.Delete(hunter);
                    return;
                case GoingHome:
                    if (Advance(hunter, WalkImage) is not { } isHome) return;
                    if (looksAround && Find(hunter, WayHome) is { } other) Chase(hunter, other);
                    else if (isHome) _city.FigureStore.Delete(hunter);
                    return;
                default:
                    (hunter.Action, hunter.Wait) = (Choosing, 0);
                    return;
            }
        }

        private static void Show(Figure hunter, int first) => hunter.Image = first + hunter.Facing + Directions * hunter.Frame;

        /// <summary>
        /// A step on the way, which is only traced in the middle of a cell. True if it is there, and null if it cannot go
        /// on by itself: it waits for a boat, or there is no way and it is lost.
        /// </summary>
        private bool? Advance(Figure hunter, int image)
        {
            var action = hunter.Action;
            if (Walking.IsAtCrossing(hunter) && hunter.Route == 0)
            {
                if (hunter.At == hunter.Destination)
                {
                    hunter.RouteLength = 0;
                    return true;
                }
                if (!walking.Head(hunter, hunter.Destination))
                {
                    _city.FigureStore.Delete(hunter);
                    return null;
                }
            }
            bool isGoing = walking.Walk(hunter);
            if (!hunter.InUse || hunter.Action != action) return null;
            if (isGoing) Show(hunter, image);
            else _city.FigureStore.ClearRoute(hunter);
            return !isGoing;
        }

        private void GoTo(Figure hunter, (int X, int Y) to, FigureAction action)
        {
            _city.FigureStore.ClearRoute(hunter);
            (hunter.Destination, hunter.Action) = (to, action);
        }

        /// <summary>
        /// The closest animal, on foot, that is not of the hunters of another lodge, or null. As in the original, they do not
        /// look for any while the way they are on is longer than that, and several of a lodge may go after the same one.
        /// </summary>
        private Figure? Find(Figure hunter, int longestWay)
        {
            if (hunter.RouteLength > longestWay) return null;
            var preys = new Dictionary<(int X, int Y), Figure>();
            foreach (var prey in _city.Figures().Where(f => IsAlive(f.Id) && (f.HuntedBy == 0 || f.HuntedBy == hunter.Building)).Take(MostPreys)) preys[prey.At] = prey;
            return Paths.FirstOf(scene.Map, hunter.At, preys.Keys, FigureType.CrossingOf(Hunter)) is { } at ? preys[at] : null;
        }

        private void Chase(Figure hunter, Figure prey)
        {
            GoTo(hunter, prey.At, Chasing);
            hunter.Target = prey.Id;
            prey.HuntedBy = hunter.Building;
        }

        /// <summary>Follows the animal, or shoots if it is within reach.</summary>
        private void Approach(Figure hunter, Figure prey)
        {
            GoTo(hunter, prey.At, Chasing);
            prey.HuntedBy = hunter.Building;
            if (Distance(hunter.At, prey.At) > ShotReach) return;
            (hunter.Action, hunter.Wait) = (Shooting, 0);
            int side = Array.IndexOf(Paths.Directions, (Math.Sign(prey.At.X - hunter.At.X), Math.Sign(prey.At.Y - hunter.At.Y)));
            hunter.FightSide = (byte)Math.Max(0, side);
        }

        /// <summary>The spear goes to where the animal was when the hunter took aim.</summary>
        private void Throw(Figure hunter)
        {
            if (walking.Appear(Spear, hunter.At, default) is not { } spear) return;
            spear.Building = hunter.Id;
            spear.Fine     = hunter.Fine;
            Walking.Aim(spear, hunter.Destination);
            spear.Image = IsHumid ? HumidSpearImage : Fighters.ImageOfMissile(spear);
            Shot?.Invoke(hunter);
        }

        /// <summary>It hits the animal that is in the cell it goes over. If it falls without any, the hunter looks for another.</summary>
        public void MoveSpear(Figure spear)
        {
            bool isFlying = true;
            for (int i = 0; i < SpearSteps && isFlying; i++) isFlying = walking.Approach(spear);
            var hunter = _city.Figure(spear.Building);
            bool isWaited = hunter is { InUse: true, Type: Hunter, Action: Shooting };
            foreach (int type in new[] { Antelope, Birds, Ostrich })
            {
                if (_city.FiguresAt(spear.At.X, spear.At.Y).Where(f => f.Type == type).FirstOrNull() is not { } prey) continue;
                if (!IsAlive(prey.Id)) break;
                _city.FigureStore.ClearRoute(prey);
                (prey.Action, prey.Wait, prey.Frame) = (Dying, 0, 0);
                Hit?.Invoke(prey);
                if (isWaited)
                {
                    GoTo(hunter, prey.At, Fetching);
                    hunter.Target = prey.Id;
                }
                _city.FigureStore.Delete(spear);
                return;
            }
            if (isFlying && ++spear.Wait <= LongestFlight)
            {
                if (IsHumid) spear.Image = HumidSpearImage + (spear.Image - HumidSpearImage + 1) % SpearFrames;
                return;
            }
            if (isWaited) hunter.Action = Choosing;
            _city.FigureStore.Delete(spear);
        }

        private void Start(Figure figure, FigureAction action, int wait)
        {
            _city.FigureStore.ClearRoute(figure);
            (figure.Action, figure.Wait) = (action, wait);
        }

        /// <summary>The animal that lives there, or birds if there is none.</summary>
        internal static int QuarryOf(SavedCity city) => city.Figures().Select(f => f.Type).FirstOrDefault(type => type is Birds or Ostrich or Antelope, Birds);

        private bool IsAlive(int id) => id > 0 && _city.Figure(id) is { InUse: true, Type: Birds or Ostrich or Antelope } prey
            && prey.Action is not (Dying or Reborn or Combat.Dying);

        /// <summary>The animal is gone, and its herd will have another. Those without a herd come back some time after, one by one.</summary>
        private void TakeAway(Figure prey)
        {
            if (prey is not { InUse: true, Type: Birds or Ostrich or Antelope }) return;
            if (herds.Has(prey))
            {
                _city.FigureStore.Delete(prey);
                return;
            }
            int last = _city.Figures().Where(f => f.Type == prey.Type && f.Action == Reborn).Select(f => f.Wait).DefaultIfEmpty(0).Max();
            _city.FigureStore.ClearRoute(prey);
            _city.FigureStore.Move(prey, prey.Source);
            prey.Fine     = (prey.Source.X * Figure.CellLength, prey.Source.Y * Figure.CellLength);
            prey.IsHidden = true;
            prey.HuntedBy = 0;
            (prey.Action, prey.Wait) = (Reborn, last + (TempleComplexes.GivesGame(_city) ? RebornTime / 2 : RebornTime));
        }

        /// <summary>How each animal of the herds looks: first images, and their pace.</summary>
        private sealed record Look(int Walk, int Run, int Death, int Eat, int LookAround, int Alert, int Pace);
        private static readonly Dictionary<int, Look> Looks = new()
        {
            [Ostrich]  = new(8505, 8505, 8601, 8665, 8729, 8729, Pace: 9),
            [Antelope] = new(17185, 17609, 17281, 17385, 17513, 17185, Pace: 15),
        };
        private const int Poses = 8, WalkPoses = 12, Directions = 8;

        private const FigureAction Deciding = (FigureAction)8, Strolling = (FigureAction)10, Uneasy = (FigureAction)15, Looking = (FigureAction)19;
        internal const FigureAction Alert = (FigureAction)14, Running = (FigureAction)16;
        private const int ShortestRest = 150, LongestRest = 300, RestAfterLosingWay = 100;
        private const int AlertTime = 21, RunShare = 4;
        // How near they notice who is dangerous, run from them, and notice the others of the herd that are alert or running.
        private const int DangerReach = 6, RunReach = 2, AlertReach = 3, RunnerReach = 1;

        /// <summary>The herd eats, looks around and moves a little now and then. When someone dangerous comes it is alert, and runs if they are close.</summary>
        public void MoveAnimal(Figure animal)
        {
            // The hunters of another lodge may have it when those who were after it are no more.
            if (animal.HuntedBy != 0 && _city.Building(animal.HuntedBy) is not { InUse: true, Type: BuildingCatalog.HuntingLodge, Team: > 0, Workers: > 0 }) animal.HuntedBy = 0;
            if (animal.Action == Reborn)
            {
                if (--animal.Wait > 0) return;
                animal.IsHidden = false;
                if (animal.Type == Birds) // it flies at once
                {
                    Start(animal, Deciding, 0);
                    return;
                }
                Rest(animal);
            }
            if (animal.Action == Dying && ++animal.Wait > BodyTime) // nobody came for it
            {
                TakeAway(animal);
                return;
            }
            if (animal.Type == Birds)
            {
                Fly(animal);
                return;
            }
            var look = Looks[animal.Type];
            bool isWatching = false;
            switch (animal.Action)
            {
                case Dying:
                    animal.Frame = (byte)Math.Min(animal.Frame + 1, Poses - 1);
                    animal.Image = look.Death + animal.Frame;
                    return;
                case Strolling when walking.Walk(animal, look.Pace): isWatching = Walking.IsAtCrossing(animal); break; // it only stops in the middle of a cell
                case Running when walking.Walk(animal, FigureModels.TwiceAsFast(look.Pace)): break;
                case Running: // it stops, as alert as it was
                    _city.FigureStore.ClearRoute(animal);
                    (animal.Action, animal.Frame) = (Alert, 0);
                    break;
                case Alert or Uneasy: isWatching = true; break;
                case Idle: isWatching = Wait(animal, () => herds.SendNearHerd(animal) ? Strolling : null); break;
                case Looking: isWatching = Wait(animal, () => Idle); break;
                default: Rest(animal); break;
            }
            if (isWatching) Beware(animal);
            int poses = animal.Action is Strolling or Running ? WalkPoses : Poses;
            animal.Frame = (byte)((animal.Frame + 1) % poses);
            Show(animal);
        }

        /// <summary>The animals that rest in these cells go to one beside them.</summary>
        public void MakeRoom(IReadOnlyCollection<(int X, int Y)> cells)
        {
            foreach (var each in cells.SelectMany(at => _city.FiguresAt(at.X, at.Y)).Where(IsResting).ToArray())
            {
                var animal = each;
                var around = cells.SelectMany(at => Paths.Directions.Select(way => (X: at.X + way.X, Y: at.Y + way.Y))).Distinct().Except(cells)
                    .Where(at => herds.CanBe(animal.Type, at)).ToArray();
                scene.Random.Shuffle(around);
                foreach (var at in around)
                {
                    if (!herds.Send(animal, at)) continue;
                    (animal.Action, animal.Frame) = (Strolling, 0);
                    break;
                }
            }
        }

        internal static bool IsFlying(Figure birds) => birds.Action is Chasing or Strolling;

        private static bool IsResting(Figure figure) => IsAnimal(figure.Type) && !figure.IsHidden && (figure.Action is Idle or Looking or Deciding);

        private const int FlightImage = 6555, FallImage = 6580, FlightFrames = 25, StepsPerFrame = 2;

        /// <summary>Each figure is a whole flock, always on the wing. It goes from one place to another near its nest, and nobody scares it.</summary>
        private void Fly(Figure birds)
        {
            switch (birds.Action)
            {
                case Dying:
                    birds.Image = birds.Frame < FlightFrames ? FallImage + birds.Frame++ : 0;
                    return;
                case Chasing or Strolling:
                    if (!walking.Walk(birds)) Start(birds, Idle, scene.Random.Next(ShortestRest, LongestRest));
                    break;
                default:
                    if (--birds.Wait > 0) break;
                    _city.FigureStore.ClearRoute(birds);
                    if (herds.SendNearHerd(birds)) birds.Action = Strolling;
                    else birds.Wait = RestAfterLosingWay;
                    break;
            }
            birds.Frame = (byte)((birds.Frame + 1) % (FlightFrames * StepsPerFrame));
            ShowFlight(birds);
        }

        private static void ShowFlight(Figure birds) => birds.Image = FlightImage + birds.Frame % (FlightFrames * StepsPerFrame) / StepsPerFrame;

        /// <summary>Waits, and then does what comes next. True once in each turn of its images.</summary>
        private bool Wait(Figure animal, Func<FigureAction?> next)
        {
            if (animal.Wait > 0) animal.Wait--;
            if (animal.Frame < Poses - 1) return false;
            if (animal.Wait > 0) return true;
            _city.FigureStore.ClearRoute(animal);
            if (next() is not { } action) animal.Wait = RestAfterLosingWay;
            else (animal.Action, animal.Frame) = (action, 0);
            return false;
        }

        private void Rest(Figure animal)
        {
            Start(animal, scene.Random.Next(2) == 0 ? Idle : Looking, scene.Random.Next(ShortestRest, LongestRest));
            animal.Frame = 0;
        }

        private void Watch(Figure animal, FigureAction how)
        {
            Start(animal, how, AlertTime);
            animal.Frame = 0;
        }

        /// <summary>What it does about the others of the herd and about who is dangerous.</summary>
        private void Beware(Figure animal)
        {
            bool isWatching = animal.Action is Alert or Uneasy;
            if (Closest(animal, RunnerReach, f => Looks.ContainsKey(f.Type) && f.Action == Running) is { } runner)
            {
                if (!isWatching) Watch(animal, Uneasy);
                else if ((X: runner.Destination.X + scene.Random.Next(-2, 2), Y: runner.Destination.Y + scene.Random.Next(-2, 2)) is var to && herds.CanBe(animal.Type, to)) Run(animal, to);
                return;
            }
            if (animal.Action != Alert)
            {
                if (Closest(animal, AlertReach, f => Looks.ContainsKey(f.Type) && f.Action == Alert) != null) Watch(animal, Uneasy);
                else if (Closest(animal, DangerReach, IsDangerous) != null) Watch(animal, Alert);
            }
            else if (Closest(animal, RunReach, IsDangerous) is { } danger && scene.Random.Next(RunShare) == 0 && RunFrom(animal, danger.At)) return;
            if (animal.Action is Alert or Uneasy && --animal.Wait <= 0) Rest(animal);
        }

        private static bool IsDangerous(Figure figure) => figure.Type is Hunter or Beasts.Crocodile or Beasts.Hyena or Beasts.Hippopotamus;

        private Figure? Closest(Figure animal, int reach, Func<Figure, bool> isIt) =>
            _city.Figures().Where(f => f.Id != animal.Id && !f.IsHidden && Distance(f.At, animal.At) <= reach && isIt(f))
                .OrderBy(f => Distance(f.At, animal.At)).FirstOrNull();

        /// <summary>
        /// Goes to a cell beside it, the first one it can from the side opposite to the danger on. The original looks at that
        /// cell, which must be far from what people build, but then goes to the one that mirrors it from east to west.
        /// </summary>
        private bool RunFrom(Figure animal, (int X, int Y) danger)
        {
            var away = (X: Math.Sign(animal.At.X - danger.X), Y: Math.Sign(animal.At.Y - danger.Y));
            int side = Math.Max(0, Array.IndexOf(Paths.Directions, away));
            foreach (var way in Enumerable.Range(side, Directions - 1).Select(i => Paths.Directions[i % Directions]))
            {
                var at = (X: animal.At.X + way.X, Y: animal.At.Y + way.Y);
                if (herds.CanBe(animal.Type, at) && scene.Pleasantness[at.X, at.Y] == 0 && Run(animal, (animal.At.X - way.X, at.Y))) return true;
            }
            return false;
        }

        private bool Run(Figure animal, (int X, int Y) to)
        {
            if (to == animal.At) return false;
            _city.FigureStore.ClearRoute(animal);
            if (!walking.Head(animal, to)) return false;
            (animal.Action, animal.Frame) = (Running, 0);
            return true;
        }

        /// <summary>The files of the missions were made with other image numbers, so those in them are of no use.</summary>
        public void ShowAnimals()
        {
            foreach (var animal in _city.Figures().Where(f => IsAnimal(f.Type) && f.Action is not (Dying or Reborn)))
                if (animal.Type == Birds) ShowFlight(animal);
                else Show(animal);
        }

        private static void Show(Figure animal)
        {
            var look = Looks[animal.Type];
            int first = animal.Action switch { Alert or Uneasy => look.Alert, Looking => look.LookAround, Idle or Deciding => look.Eat, Running => look.Run, _ => look.Walk };
            animal.Image = first + animal.Facing % Directions + (animal.Action is Alert or Uneasy ? 0 : Directions * animal.Frame);
        }

        public static bool IsAnimal(int type) => type is Birds or Ostrich or Antelope;

        private static int Distance((int X, int Y) a, (int X, int Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }
}
