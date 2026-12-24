using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Hunters of the lodges: they stalk an animal, shoot it and bring its meat home.</summary>
    internal class Hunting(CityScene scene, Walking walking)
    {
        public const int Hunter = 73;

        private const FigureAction Choosing = (FigureAction)8, Chasing = (FigureAction)9, PickingUp = (FigureAction)10,
            Fetching = (FigureAction)11, Carrying = (FigureAction)12, Resting = (FigureAction)14, Shooting = (FigureAction)15;
        private const FigureAction Dying = (FigureAction)12, Reborn = (FigureAction)24, Idle = (FigureAction)18;

        private const int Birds = 68, Ostrich = 69, Antelope = 70;
        private const int Hunters = 3, ShotReach = 2;
        private const int MeatPerAnimal = 100, FullLodge = 500;
        private const int ShootingTime = 12, PickUpTime = 20, RestTime = 24, RetryTime = 50, RebornTime = 51;
        private const int WalkImage = 3339, ShootImage = 3435, CarryImage = 3875, DeadOstrichImage = 8608;

        private readonly SavedCity _city = scene.City;

        public void Send(Building lodge)
        {
            if (lodge.Type != BuildingCatalog.HuntingLodge || lodge.Team >= Hunters) return;
            if (Services.DaysBetween(lodge.Workers * 100 / scene.Models[lodge.Type].Employees) is not { } days) return;
            if (++lodge.DaysSinceWalker <= days) return;
            lodge.DaysSinceWalker = 0;
            if (walking.Appear(Hunter, lodge.Road, Choosing) is not { } hunter) return;
            hunter.Building = lodge.Id;
            hunter.Image    = WalkImage;
            lodge.Team++;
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
            if (walking.Head(hunter, prey.At)) hunter.Action = Fetching;
            else Start(hunter, PickingUp, PickUpTime);
        }

        private bool IsAlive(int id) => id > 0 && _city.Figure(id) is { InUse: true, Type: Birds or Ostrich or Antelope } prey
            && prey.Action != Dying && prey.Action != Reborn;

        /// <summary>The animal is gone, and another joins the herd soon after.</summary>
        private void TakeAway(Figure prey)
        {
            if (prey is not { InUse: true, Type: Birds or Ostrich or Antelope }) return;
            _city.MoveFigure(prey, prey.Source);
            prey.Fine     = (prey.Source.X * Figure.CellLength, prey.Source.Y * Figure.CellLength);
            prey.IsHidden = true;
            (prey.Action, prey.Wait) = (Reborn, RebornTime);
        }

        /// <summary>Animals that come back to the herd. The others stay where they are.</summary>
        public void MoveAnimal(Figure animal)
        {
            if (animal.Action == Reborn)
            {
                if (--animal.Wait > 0) return;
                animal.IsHidden = false;
                animal.Action   = Idle;
            }
            if (animal.Type != Ostrich || animal.Action == Dying) return;
            animal.Frame = (byte)((animal.Frame + 1) % (EatingPoses * LookingPoses * StepsPerPose));
            Show(animal);
        }

        /// <summary>The files of the missions were made with other image numbers, so those in them are of no use.</summary>
        public void ShowAnimals()
        {
            foreach (var animal in _city.Figures().Where(f => f.Type == Ostrich && f.Action != Dying && f.Action != Reborn)) Show(animal);
        }

        private static void Show(Figure ostrich) => ostrich.Image = (ostrich.Action == Looking ? LookingImage : EatingImage)
            + ostrich.Direction % Directions + ostrich.Frame / StepsPerPose % (ostrich.Action == Looking ? LookingPoses : EatingPoses) * Directions;

        private const FigureAction Looking = (FigureAction)19;
        private const int EatingImage = 8673, LookingImage = 8737;
        // The pace is not the measured one.
        private const int Directions = 8, EatingPoses = 8, LookingPoses = 7, StepsPerPose = 4;

        public static bool IsAnimal(int type) => type is Birds or Ostrich or Antelope;

        private static int Distance((int X, int Y) a, (int X, int Y) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }
}
