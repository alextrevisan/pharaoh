using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Hunters of the lodges: they stalk an animal, shoot it and bring its meat home.</summary>
    internal class Hunting(CityScene scene, Walking walking, Herds herds)
    {
        public const int Hunter = 73;

        /// <summary>A hunter shot this animal.</summary>
        public event Action<Figure, Figure>? Shot;

        internal const FigureAction Carrying = (FigureAction)12;
        private const FigureAction Choosing = (FigureAction)8, Chasing = (FigureAction)9, PickingUp = (FigureAction)10,
            Fetching = (FigureAction)11, Resting = (FigureAction)14, Shooting = (FigureAction)15;
        internal const FigureAction Dying = (FigureAction)12;
        private const FigureAction Reborn = (FigureAction)24, Idle = (FigureAction)18;

        internal const int Birds = 68, Ostrich = 69, Antelope = 70;
        private const int Hunters = 3, ShotReach = 2;
        private const int MeatPerAnimal = 100, FullLodge = 500;
        private const int ShootingTime = 12, DyingTime = 20, PickUpTime = 18, RestTime = 24, RetryTime = 50, LongestDelay = 32;
        private const int RebornTime = 90; // of those without a herd
        private const int WalkImage = 3339, ShootImage = 3435, CarryImage = 3875;

        private readonly SavedCity _city = scene.City;

        public void Send(Building lodge)
        {
            if (lodge.Type != BuildingCatalog.HuntingLodge) return;
            int staff = lodge.Workers * 100 / scene.Models[lodge.Type].Employees;
            int team  = Math.Min((FullLodge - lodge.Goods) / MeatPerAnimal, staff >= 100 ? Hunters : staff >= 75 ? 2 : staff >= 25 ? 1 : 0);
            while (lodge.Team < team && Leave(lodge)) { }
        }

        private bool Leave(Building lodge)
        {
            if (walking.Appear(Hunter, lodge.Road, Choosing) is not { } hunter) return false;
            hunter.Building = lodge.Id;
            hunter.Image    = WalkImage;
            hunter.Wait     = scene.Random.Next(LongestDelay);
            lodge.Team++;
            return true;
        }

        public void Move(Figure hunter)
        {
            var lodge = _city.Building(hunter.Building);
            if (!lodge.InUse || lodge.Type != BuildingCatalog.HuntingLodge)
            {
                _city.DeleteFigure(hunter);
                return;
            }
            switch (hunter.Action)
            {
                case Choosing:
                    if (--hunter.Wait > 0) return;
                    hunter.IsHidden = false;
                    if (!Choose(hunter)) hunter.Wait = RetryTime;
                    return;
                case Chasing:
                    if (!IsAlive(hunter.Target)) Start(hunter, Choosing, 0);
                    else if (Walking.IsAtCrossing(hunter) && Distance(hunter.At, _city.Figure(hunter.Target).At) <= ShotReach) Start(hunter, Shooting, ShootingTime);
                    else if (walking.Walk(hunter)) Walking.Animate(hunter, WalkImage);
                    else Start(hunter, Choosing, 0);
                    return;
                case Shooting:
                    Walking.Animate(hunter, ShootImage);
                    if (--hunter.Wait > 0) return;
                    if (!IsAlive(hunter.Target)) Start(hunter, Choosing, 0);
                    else Shoot(hunter, _city.Figure(hunter.Target));
                    return;
                case Fetching:
                    if (walking.Walk(hunter)) Walking.Animate(hunter, WalkImage);
                    else PickUp(hunter);
                    return;
                case PickingUp:
                    if (--hunter.Wait > 0) return;
                    if (hunter.Target != 0) TakeAway(_city.Figure(hunter.Target));
                    hunter.Target = 0;
                    if (walking.Head(hunter, lodge.Road)) hunter.Action = Carrying;
                    else Start(hunter, PickingUp, PickUpTime); // cut off from the lodge: keeps trying
                    return;
                case Carrying:
                    if (walking.Walk(hunter))
                    {
                        Walking.Animate(hunter, CarryImage);
                        return;
                    }
                    lodge.Goods    += MeatPerAnimal;
                    hunter.IsHidden = true;
                    Start(hunter, Resting, RestTime);
                    return;
                case Resting:
                    if (--hunter.Wait <= 0 && lodge.Goods < FullLodge) Start(hunter, Choosing, 0);
                    return;
            }
        }

        /// <summary>Birds are light, and the others take a while to load.</summary>
        private void PickUp(Figure hunter)
        {
            var prey = _city.Figure(hunter.Target);
            Start(hunter, PickingUp, prey.Type == Birds ? 0 : PickUpTime);
            TakeAway(prey);
            hunter.Target = 0;
        }

        private void Start(Figure figure, FigureAction action, int wait)
        {
            _city.ClearRoute(figure);
            (figure.Action, figure.Wait) = (action, wait);
        }

        /// <summary>Goes after the closest animal nobody else is after.</summary>
        private bool Choose(Figure hunter)
        {
            var taken = _city.Figures().Where(f => f.Type == Hunter && f.Id != hunter.Id).Select(f => f.Target).ToHashSet();
            foreach (var prey in _city.Figures().Where(f => IsAlive(f.Id) && !taken.Contains(f.Id))
                         .OrderBy(f => Distance(f.At, hunter.At)).Take(Hunters).ToArray())
            {
                if (!walking.Head(hunter, prey.At)) continue;
                hunter.Target = prey.Id;
                hunter.Action = Chasing;
                return true;
            }
            return false;
        }

        private void Shoot(Figure hunter, Figure prey)
        {
            _city.ClearRoute(prey);
            (prey.Action, prey.Wait, prey.Frame) = (Dying, DyingTime, 0);
            Shot?.Invoke(hunter, prey);
            if (walking.Head(hunter, prey.At)) hunter.Action = Fetching;
            else PickUp(hunter);
        }

        /// <summary>The animal that lives there, or birds if there is none.</summary>
        internal static int QuarryOf(SavedCity city) => city.Figures().Select(f => f.Type).FirstOrDefault(type => type is Birds or Ostrich or Antelope, Birds);

        private bool IsAlive(int id) => id > 0 && _city.Figure(id) is { InUse: true, Type: Birds or Ostrich or Antelope } prey
            && prey.Action != Dying && prey.Action != Reborn;

        /// <summary>The animal is gone, and its herd will have another. Those without a herd come back some time after, one by one.</summary>
        private void TakeAway(Figure prey)
        {
            if (prey is not { InUse: true, Type: Birds or Ostrich or Antelope }) return;
            if (herds.Has(prey))
            {
                _city.DeleteFigure(prey);
                return;
            }
            int last = _city.Figures().Where(f => f.Type == prey.Type && f.Action == Reborn).Select(f => f.Wait).DefaultIfEmpty(0).Max();
            _city.ClearRoute(prey);
            _city.MoveFigure(prey, prey.Source);
            prey.Fine     = (prey.Source.X * Figure.CellLength, prey.Source.Y * Figure.CellLength);
            prey.IsHidden = true;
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
        private const int AlertTime = 20, RunShare = 4;
        // How near they notice who is dangerous, run from them, and notice the others of the herd that are alert or running.
        private const int DangerReach = 6, RunReach = 2, AlertReach = 3, RunnerReach = 1;

        /// <summary>The herd eats, looks around and moves a little now and then. When someone dangerous comes it is alert, and runs if they are close.</summary>
        public void MoveAnimal(Figure animal)
        {
            if (animal.Action == Reborn)
            {
                if (--animal.Wait > 0) return;
                animal.IsHidden = false;
                Rest(animal);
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
                case Strolling when walking.Walk(animal, look.Pace): break;
                case Running when walking.Walk(animal, FigureModels.TwiceAsFast(look.Pace)): break;
                case Running: Watch(animal, Alert); break;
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
                    _city.ClearRoute(birds);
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
            _city.ClearRoute(animal);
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
                else Run(animal, (runner.Destination.X + scene.Random.Next(-2, 2), runner.Destination.Y + scene.Random.Next(-2, 2)));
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
                .OrderBy(f => Distance(f.At, animal.At)).Cast<Figure?>().FirstOrDefault();

        /// <summary>Goes to a cell beside it, the first one it can from the side opposite to the danger on.</summary>
        private bool RunFrom(Figure animal, (int X, int Y) danger)
        {
            var away = (X: Math.Sign(animal.At.X - danger.X), Y: Math.Sign(animal.At.Y - danger.Y));
            int side = Math.Max(0, Array.IndexOf(Paths.Directions, away));
            return Enumerable.Range(side, Directions - 1).Select(i => Paths.Directions[i % Directions])
                .Any(to => Run(animal, (animal.At.X + to.X, animal.At.Y + to.Y)));
        }

        private bool Run(Figure animal, (int X, int Y) to)
        {
            if (to == animal.At || !herds.CanBe(animal.Type, to)) return false;
            _city.ClearRoute(animal);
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
