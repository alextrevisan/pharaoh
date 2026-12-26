using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Hunters of the lodges: they stalk an animal, shoot it and bring its meat home.</summary>
    internal class Hunting(CityScene scene, Walking walking)
    {
        public const int Hunter = 73;

        internal const FigureAction Carrying = (FigureAction)12;
        private const FigureAction Choosing = (FigureAction)8, Chasing = (FigureAction)9, PickingUp = (FigureAction)10,
            Fetching = (FigureAction)11, Resting = (FigureAction)14, Shooting = (FigureAction)15;
        private const FigureAction Dying = (FigureAction)12, Reborn = (FigureAction)24, Idle = (FigureAction)18;

        internal const int Birds = 68, Ostrich = 69, Antelope = 70;
        private const int Hunters = 3, ShotReach = 2;
        private const int MeatPerAnimal = 100, FullLodge = 500;
        private const int ShootingTime = 12, PickUpTime = 20, RestTime = 24, RetryTime = 50, LongestDelay = 32;
        private const int RebornTime = 90; // measured: between 78 and 100
        private const int WalkImage = 3339, ShootImage = 3435, CarryImage = 3875, DeadOstrichImage = 8608;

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
                    else Start(hunter, PickingUp, PickUpTime);
                    return;
                case PickingUp:
                    if (--hunter.Wait > 0) return;
                    TakeAway(_city.Figure(hunter.Target));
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
            (prey.Action, prey.Wait) = (Dying, PickUpTime);
            if (prey.Type == Ostrich) prey.Image = DeadOstrichImage;
            Scare(hunter.At, prey.Id);
            if (walking.Head(hunter, prey.At)) hunter.Action = Fetching;
            else Start(hunter, PickingUp, PickUpTime);
        }

        /// <summary>The animal that lives there, or birds if there is none.</summary>
        internal static int QuarryOf(SavedCity city) => city.Figures().Select(f => f.Type).FirstOrDefault(type => type is Birds or Ostrich or Antelope, Birds);

        private bool IsAlive(int id) => id > 0 && _city.Figure(id) is { InUse: true, Type: Birds or Ostrich or Antelope } prey
            && prey.Action != Dying && prey.Action != Reborn;

        /// <summary>The animal is gone. Another joins the herd some time after, and they only come one by one.</summary>
        private void TakeAway(Figure prey)
        {
            if (prey is not { InUse: true, Type: Birds or Ostrich or Antelope }) return;
            int last = _city.Figures().Where(f => f.Type == prey.Type && f.Action == Reborn).Select(f => f.Wait).DefaultIfEmpty(0).Max();
            _city.ClearRoute(prey);
            _city.MoveFigure(prey, prey.Source);
            prey.Fine     = (prey.Source.X * Figure.CellLength, prey.Source.Y * Figure.CellLength);
            prey.IsHidden = true;
            (prey.Action, prey.Wait) = (Reborn, last + (TempleComplexes.GivesGame(_city) ? RebornTime / 2 : RebornTime));
        }

        /// <summary>The herd eats, looks around, moves a little now and then and runs from the hunters.</summary>
        public void MoveAnimal(Figure animal)
        {
            if (animal.Action == Reborn)
            {
                if (--animal.Wait > 0) return;
                animal.IsHidden = false;
                Rest(animal);
            }
            // The other animals stand still.
            if (animal.Type != Ostrich || animal.Action == Dying) return;
            switch (animal.Action)
            {
                case Strolling when walking.Walk(animal): Walking.Animate(animal, StrollImage); return;
                case Running when walking.Walk(animal): Walking.Animate(animal, RunImage, RunPoses); return;
                case Running:
                    Start(animal, Alert, scene.Random.Next(ShortestRest, LongestAlert));
                    break;
                case Strolling:
                    Rest(animal);
                    break;
                default:
                    if (--animal.Wait > 0) break;
                    if (scene.Random.Next(RestsPerStroll) > 0 || !Go(animal, animal.Source, Strolling)) Rest(animal);
                    break;
            }
            animal.Frame = (byte)((animal.Frame + 1) % (EatingPoses * LookingPoses * StepsPerPose));
            Show(animal);
        }

        private void Rest(Figure animal) =>
            Start(animal, scene.Random.Next(2) == 0 ? Idle : Looking, scene.Random.Next(ShortestRest, LongestRest));

        /// <summary>Sets out to a random cell near this one. False if it cannot be reached.</summary>
        private bool Go(Figure animal, (int X, int Y) near, FigureAction how)
        {
            var to = (X: near.X + scene.Random.Next(-StrollReach, StrollReach + 1), Y: near.Y + scene.Random.Next(-StrollReach, StrollReach + 1));
            if (to == animal.At || !scene.Map.Contains(to.X, to.Y) || !walking.Head(animal, to)) return false;
            animal.Action = how;
            return true;
        }

        /// <summary>A shot scares the animals around, which run to the side away from it.</summary>
        private void Scare((int X, int Y) shot, int prey)
        {
            foreach (var animal in _city.Figures().Where(f => f.Type == Ostrich && f.Id != prey && IsAlive(f.Id) && Distance(f.At, shot) <= ScareReach).ToArray())
            {
                var away = (animal.At.X + Math.Sign(animal.At.X - shot.X) * StrollReach, animal.At.Y + Math.Sign(animal.At.Y - shot.Y) * StrollReach);
                _city.ClearRoute(animal);
                if (!Go(animal, away, Running)) Start(animal, Alert, scene.Random.Next(ShortestRest, LongestAlert));
            }
        }

        /// <summary>The files of the missions were made with other image numbers, so those in them are of no use.</summary>
        public void ShowAnimals()
        {
            foreach (var animal in _city.Figures().Where(f => f.Type == Ostrich && f.Action is not (Dying or Reborn))) Show(animal);
        }

        private static void Show(Figure ostrich) => ostrich.Image = ostrich.Direction % Directions + ostrich.Action switch
        {
            Alert   => AlertImage,
            Looking => LookingImage + ostrich.Frame / StepsPerPose % LookingPoses * Directions,
            _       => EatingImage + ostrich.Frame / StepsPerPose % EatingPoses * Directions,
        };

        private const FigureAction Strolling = (FigureAction)10, Alert = (FigureAction)14, Running = (FigureAction)16, Looking = (FigureAction)19;
        private const int StrollImage = 8505, RunImage = 8609, EatingImage = 8673, AlertImage = 8729, LookingImage = 8737;
        private const int Directions = 8, RunPoses = 8, EatingPoses = 8, LookingPoses = 7;

        // The waits are within those seen in the original. The pace, how often they move and how far were not measured.
        private const int ShortestRest = 60, LongestRest = 280, LongestAlert = 290;
        private const int StepsPerPose = 4, RestsPerStroll = 4, StrollReach = 3, ScareReach = 6;

        public static bool IsAnimal(int type) => type is Birds or Ostrich or Antelope;

        private static int Distance((int X, int Y) a, (int X, int Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }
}
