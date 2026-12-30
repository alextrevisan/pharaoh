using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What a ship is told to do. Engaging and seeking are for warships, and the last three for transports.</summary>
    public enum ShipOrder { Hold, Engage, Seek, Repair, Return, Evade, Embark, Disembark }

    /// <summary>
    /// The ships of the city. A warship stays at its wharf, or where it is told to, and shoots and rams the enemies that come
    /// close, or looks for them all over the river. When it is badly hurt it goes to a shipwright by itself.
    /// </summary>
    internal partial class Navy(CityScene scene, Walking walking, Combat combat, Shipwrights shipwrights, Army army)
    {
        public const int Transport = FigureType.Transport, Warship = FigureType.Warship;

        public const FigureAction Sinking = Combat.Dying, New = Fishing.New, Seeking = (FigureAction)10, ToWharf = (FigureAction)11, ToRepair = (FigureAction)13,
            InRepair = (FigureAction)15, Abroad = (FigureAction)18, Holding = (FigureAction)20, Engaging = (FigureAction)23, Attacking = (FigureAction)24;
        // What it is at within those orders.
        internal const int Chasing = 9, Looking = 16, Defending = 21, OnGuard = 22;

        // Four images of 8 sides sailing, those of sinking, and 8 standing still.
        private const int TransportImage = 2760, WarshipImage = 7870, ToSinking = 32, ToStill = 43;
        private const int Frames = 12, StepsPerImage = 3, StepsToLeave = 50, StepsToTurn = 20, StepsToRetry = 25;
        private const int Anywhere = 228, GuardReach = 10, TurnReach = 5, BadlyHurt = 15, WeakShare = 20;
        // The crew rows hard until it is tired, rests, and is slow for a while.
        private const byte Fresh = 0, Slow = 1, Resting = 2;
        private const int StepsOfRest = 200;
        // How much each kind of enemy is worth, in cells of distance.
        private const int LoadedTransport = 25, LandedSoldier = 17, EnemyWarship = 15, EmptyTransport = 10;

        private readonly SavedCity _city = scene.City;

        public static bool Has(int type) => type is Transport or Warship;

        /// <summary>A new ship, as strong as its kind.</summary>
        public static void Equip(Figure ship, FigureModel model)
        {
            ship.Life   = ship.MostLife = model.Strength;
            ship.Attack = model.Attack;
            ship.WeakAttack = model.Attack * WeakShare / 100;
            (ship.LongestRun, ship.Mode) = (model.Run, Looking);
            Stay(ship);
        }

        public void Move(Figure ship)
        {
            ship.Frame = (byte)((ship.Frame + 1) % Frames);
            var wharf  = _city.Building(ship.Building);
            bool hasWharf = Shipwrights.IsBoatOf(ship, wharf);
            if (ship.Action != Sinking && (!hasWharf || ship.Life <= 0))
            {
                if (ship.Action == InRepair) shipwrights.Dismiss(ship);
                (ship.Action, ship.Wait) = (Sinking, 0);
                combat.Tell(ship, Cry.Death);
                army.Drown(ship.CompanyAboard, ship);
            }
            if (hasWharf && ship.Action != New) wharf.Ship = ship.Action != Sinking && IsHome(ship) ? ship.Id : 0;
            if (ship.Action == Sinking)
            {
                Fleets.Sink(ship, FirstImage(ship) + ToSinking);
                if (ship.Wait < Fleets.StepsToSink) return;
                if (hasWharf) wharf.OrderedBoat = 0;
                _city.FigureStore.Delete(ship);
                return;
            }

            if (!IsServing(ship) && !IsInRepair(ship) && ship.Action is not (New or Sinking) && IsBadlyHurt(ship)) SendToRepair(ship);
            if ((IsServing(ship) ? Serve(ship) : ship.Type == Transport ? ActAsTransport(ship, wharf) : Act(ship, wharf)) && ship.CrewState != Resting) ship.Image = FirstImage(ship) + ship.Facing + Paths.Directions.Length * (ship.Frame / StepsPerImage);
            else Stay(ship);
        }

        private static int FirstImage(Figure ship) => ship.Type == Transport ? TransportImage : WarshipImage;
        private static void Stay(Figure ship) => ship.Image = FirstImage(ship) + ToStill + ship.Facing;

        private static int HullOf(Figure ship) => ship.Life * 100 / Math.Max(1, ship.MostLife);
        public static bool IsBadlyHurt(Figure ship) => HullOf(ship) <= BadlyHurt;

        /// <summary>True while it moves.</summary>
        private bool Act(Figure ship, Building wharf)
        {
            switch (ship.Action)
            {
                case ToWharf:
                    Shoot(ship);
                    if (Cruise(ship)) return true;
                    if (IsHome(ship)) Guard(ship);
                    return false;
                case Engaging:  return Engage(ship);
                case Seeking:   return Seek(ship);
                case Attacking: return Attack(ship);
                default:        return ActAsAny(ship, wharf);
            }
        }

        /// <summary>What warships and transports do in the same way.</summary>
        private bool ActAsAny(Figure ship, Building wharf)
        {
            if (ship.Action == WayToRepair(ship))
            {
                if (Cruise(ship)) return true;
                if (ship.At == ship.Destination) Dock(ship);
                return false;
            }
            switch (ship.Action)
            {
                case New:
                    if (++ship.Wait >= StepsToLeave) GoHome(ship, wharf);
                    return false;
                case InRepair:
                    if (_city.Building(ship.Target) is not { InUse: true, Type: BuildingCatalog.Shipwright }) (ship.Action, ship.Wait) = (New, 0);
                    return false;
                case Holding:
                    Shoot(ship);
                    if (Cruise(ship)) return true;
                    if (++ship.Wait < StepsToTurn) return false;
                    ship.Wait = 0;
                    if (NearestWarship(ship) is { } other) ship.LookAt(other.At);
                    return false;
                default:
                    (ship.Action, ship.Wait) = (New, 0);
                    return false;
            }
        }

        // ---- Orders

        public bool IsHome(Figure ship) => BerthOf(_city.Building(ship.Building)) == ship.At;

        public bool IsBoundHome(Figure ship) => BerthOf(_city.Building(ship.Building)) == ship.Destination;

        private (int X, int Y)? BerthOf(Building building) => building.InUse ? Shore.BerthOf(scene.Map, building.X, building.Y, building.Size) : null;

        /// <summary>It takes orders now. Those that are new, abroad or too hurt do not.</summary>
        public static bool Obeys(Figure ship) =>
            ship.InUse && Has(ship.Type) && !IsServing(ship) && ship.Action is not (Sinking or New) && !(IsInRepair(ship) && IsBadlyHurt(ship));

        public bool CanTake(Figure ship, ShipOrder order) => Obeys(ship) && order switch
        {
            ShipOrder.Repair => !IsInRepair(ship) && ship.Life < ship.MostLife,
            ShipOrder.Return => !IsHome(ship),
            ShipOrder.Hold   => true,
            ShipOrder.Evade     => ship.Type == Transport,
            ShipOrder.Embark    => ship.Type == Transport && !ship.HasTroops,
            ShipOrder.Disembark => ship.Type == Transport && ship.HasTroops,
            _                => ship.Type == Warship,
        };

        public void Give(Figure ship, ShipOrder order)
        {
            if (!CanTake(ship, order)) return;
            if (ship.Action == InRepair) shipwrights.Dismiss(ship);
            switch (order)
            {
                case ShipOrder.Hold:
                    Stop(ship);
                    ship.Action = Holding;
                    break;
                case ShipOrder.Engage:
                    Stop(ship);
                    Guard(ship);
                    break;
                case ShipOrder.Seek:
                    Stop(ship);
                    (ship.Action, ship.Mode) = (Seeking, Looking);
                    break;
                case ShipOrder.Evade:
                    Stop(ship);
                    Evade(ship);
                    break;
                case ShipOrder.Embark:
                    Stop(ship);
                    (ship.Action, ship.CompanyAboard) = (ToCompany, 0);
                    break;
                case ShipOrder.Disembark:
                    Stop(ship);
                    (ship.Action, ship.Landing) = (ToLanding, default);
                    break;
                case ShipOrder.Repair: SendToRepair(ship); break;
                case ShipOrder.Return: GoHome(ship, _city.Building(ship.Building)); break;
            }
        }

        /// <summary>
        /// Sends it to the water closest to a cell, where it follows the order it has, or after the enemy that is there. False if it
        /// cannot go.
        /// </summary>
        public bool Send(Figure ship, int x, int y)
        {
            if (!Obeys(ship) || ship.Action == InRepair) return false;
            if (ship.Type == Warship && EnemyAt(x, y) is { } enemy)
            {
                if (ship.Action != Attacking) ship.ActionBefore = ship.Action;
                (ship.Action, ship.Mode, ship.Prey) = (Attacking, Looking, enemy.Id);
                return true;
            }
            if (ship.Type == Transport && ship.Action == ToLanding) return Land(ship, (x, y));
            if (ship.Type == Transport && ship.Action == ToCompany && army.CompanyAt(x, y) is { } company) return Fetch(ship, company);
            if (Fleets.Nearest(scene.Map, (x, y), scene.Map.CanSail) is not { } water || !walking.Sail(ship, water)) return false;
            if (ship.Action == Attacking || IsInRepair(ship)) ship.Action = Holding;
            ship.GuardedPlace = water;
            ship.Mode         = ship.Type == Transport ? Chasing : ship.Action == Engaging ? OnGuard : Looking;
            return true;
        }

        private Figure? EnemyAt(int x, int y) =>
            (from dy in new[] { 0, -1, 1 }
             from dx in new[] { 0, -1, 1 }
             where scene.Map.Contains(x + dx, y + dy)
             from figure in _city.FiguresAt(x + dx, y + dy)
             where WorthOf(figure) > 0
             select figure).FirstOrNull();

        private void Stop(Figure ship)
        {
            _city.FigureStore.ClearRoute(ship);
            ship.Destination = ship.At;
            (ship.Prey, ship.Wait) = (0, 0);
        }

        private static void Guard(Figure ship) => (ship.Action, ship.Mode, ship.GuardedPlace) = (Engaging, OnGuard, ship.At);

        private void GoHome(Figure ship, Building wharf)
        {
            (ship.Action, ship.Wait) = (WayHome(ship), 0);
            if (BerthOf(wharf) is { } berth) Head(ship, berth);
        }

        private void SendToRepair(Figure ship)
        {
            if (shipwrights.BestFor(ship) is not { } shipwright || BerthOf(shipwright) is not { } berth) return;
            (ship.Action, ship.Wait, ship.Target) = (WayToRepair(ship), 0, shipwright.Id);
            Head(ship, berth);
        }

        /// <summary>It is in front of the shipwright, and stays only if there is no better one by now.</summary>
        private void Dock(Figure ship)
        {
            if (shipwrights.BestFor(ship) is not { } best) return;
            if (best.Id != ship.Target) SendToRepair(ship);
            else if (shipwrights.Receive(best, ship)) (ship.Action, ship.Wait) = (InRepair, 0);
        }

        // ---- Fights

        /// <summary>How much it is worth to go after someone, or zero if it is not an enemy.</summary>
        private static int WorthOf(Figure other) =>
            other is not { InUse: true, IsHidden: false } || other.Action == Combat.Dying ? 0
            : Fleets.IsWarship(other.Type) ? EnemyWarship
            : Fleets.IsTransport(other.Type) ? other.HasTroops ? LoadedTransport : EmptyTransport
            : Fighters.IsEnemy(other.Type) ? LandedSoldier : 0;

        /// <summary>The enemy most worth going after. Those on land only count within the reach of the arrows.</summary>
        private Figure? Choose(Figure ship, int reach, Func<Figure, bool>? fits = null)
        {
            if (ship.Type != Warship) return null;
            int range = combat.ModelOf(ship).Range, best = -reach;
            Figure? chosen = null;
            foreach (var other in _city.Figures())
            {
                int worth = WorthOf(other);
                if (worth == 0) continue;
                int distance = Combat.Distance(ship.At, other.At);
                if (distance > reach || !Fleets.Has(other.Type) && distance > range || worth - distance <= best || fits?.Invoke(other) == false) continue;
                (chosen, best) = (other, worth - distance);
            }
            return chosen;
        }

        private Figure? NearestWarship(Figure ship) =>
            _city.Figures().Where(other => Fleets.IsWarship(other.Type) && WorthOf(other) > 0 && Combat.Distance(ship.At, other.At) <= TurnReach)
                .OrderBy(other => Combat.Distance(ship.At, other.At)).FirstOrNull();

        /// <summary>Shoots at the best one in reach while it does something else.</summary>
        private void Shoot(Figure ship)
        {
            if (ship.Type == Warship) combat.Throw(ship, () => Choose(ship, combat.ModelOf(ship).Range));
        }

        private bool Seek(Figure ship)
        {
            if (ship.Mode == Chasing && Chase(ship)) return true;
            return Choose(ship, Anywhere) is { } foe ? GoAfter(ship, foe, Chasing) : Cruise(ship);
        }

        private bool Attack(Figure ship)
        {
            if (WorthOf(_city.Figure(ship.Prey)) == 0) (ship.Prey, ship.Mode) = (Choose(ship, Anywhere)?.Id ?? 0, Looking);
            var prey = _city.Figure(ship.Prey);
            if (ship.Prey == 0 || !Fleets.Has(prey.Type) && !IsInRange(ship, prey))
            {
                Stop(ship);
                if (ship.ActionBefore == Engaging) Guard(ship);
                else (ship.Action, ship.Mode) = (ship.ActionBefore is Seeking or ToWharf ? ship.ActionBefore : Holding, Looking);
                return false;
            }
            return ship.Mode == Chasing && Chase(ship) || GoAfter(ship, prey, Chasing);
        }

        /// <summary>False when it is where the other was, and has to look again.</summary>
        private bool Chase(Figure ship)
        {
            var prey = _city.Figure(ship.Prey);
            if (WorthOf(prey) > 0 && IsInRange(ship, prey)) combat.Throw(ship, () => prey);
            if (Charge(ship)) return true;
            ship.Mode = Looking;
            return false;
        }

        /// <summary>Goes after those who get close to the place it guards, and then back there.</summary>
        private bool Engage(Figure ship)
        {
            bool wasDefending = ship.Mode == Defending;
            if (wasDefending)
            {
                var prey = _city.Figure(ship.Prey);
                if (WorthOf(prey) > 0 && IsInRange(ship, prey) && Combat.Distance(ship.At, ship.GuardedPlace) < GuardReach)
                {
                    combat.Throw(ship, () => prey);
                    if (Charge(ship)) return true;
                }
            }
            if (Choose(ship, combat.ModelOf(ship).Range, foe => Combat.Distance(foe.At, ship.GuardedPlace) < GuardReach) is { } next) return GoAfter(ship, next, Defending);
            ship.Mode = OnGuard;
            if (wasDefending) Head(ship, ship.GuardedPlace);
            return Cruise(ship);
        }

        private bool IsInRange(Figure ship, Figure other) => Combat.Distance(ship.At, other.At) <= combat.ModelOf(ship).Range;

        /// <summary>False if it does not have to move: the other is beside it, or on land, where it only shoots.</summary>
        private bool GoAfter(Figure ship, Figure foe, int mode)
        {
            (ship.Mode, ship.Prey) = (mode, foe.Id);
            Head(ship, Fleets.Has(foe.Type) ? foe.At : ship.At);
            return ship.Route != 0;
        }

        /// <summary>Rows at full speed and rams whoever is ahead. A blow without a straight run before is much weaker.</summary>
        private bool Charge(Figure ship)
        {
            bool moves = Row(ship);
            if (ship.BlowWait > 0)
            {
                ship.BlowWait--;
                return moves;
            }
            if (Ahead(ship) is not { } other) return moves;
            bool isFull = ship.StraightRun >= combat.ModelOf(ship).Run;
            other.Life   -= Fleets.Soften(isFull ? ship.Attack : ship.WeakAttack, ship, other);
            ship.BlowWait = Fleets.StepsBetweenBlows;
            Head(ship, ship.At);
            return moves;
        }

        private Figure? Ahead(Figure ship)
        {
            var side = Paths.Directions[ship.Facing];
            return new[] { ship.At, (X: ship.At.X + side.X, Y: ship.At.Y + side.Y) }.Where(at => scene.Map.Contains(at.X, at.Y))
                .SelectMany(at => _city.FiguresAt(at.X, at.Y)).Where(other => Fleets.Has(other.Type) && WorthOf(other) > 0).FirstOrNull();
        }

        // ---- Ways

        private void Head(Figure ship, (int X, int Y) to)
        {
            if (ship.At == to || !walking.Sail(ship, to)) _city.FigureStore.ClearRoute(ship);
            ship.Destination = to;
        }

        /// <summary>Sails without hurry. If the way was cut, looks for another now and then.</summary>
        private bool Cruise(Figure ship)
        {
            if (ship.At == ship.Destination && ship.Route == 0) return false;
            if (Sail(ship, isCharging: false)) return true;
            if (ship.At == ship.Destination)
            {
                _city.FigureStore.ClearRoute(ship);
                ship.Stand();
            }
            else if (++ship.Wait >= StepsToRetry)
            {
                ship.Wait = 0;
                Head(ship, ship.Destination);
            }
            return false;
        }

        private bool Row(Figure ship)
        {
            int side = ship.Facing;
            bool moves = Sail(ship, isCharging: true);
            if (ship.Facing != side) ship.StraightRun = 0;
            if (ship.At == ship.Landing) return moves;
            ship.Landing = ship.At;
            ship.StraightRun++;
            return moves;
        }

        /// <summary>True while it has where to go, even if the crew is resting.</summary>
        private bool Sail(Figure ship, bool isCharging)
        {
            var model = combat.ModelOf(ship);
            int pace  = isCharging && ship.StraightRun >= model.Run ? model.Pace : FigureModels.TwiceAsFast(model.Pace);
            if (ship.CrewState != Fresh)
            {
                bool rests = ship.CrewState == Resting;
                if (++ship.CrewSteps >= StepsOfRest) (ship.CrewSteps, ship.CrewState) = (0, rests ? Slow : Fresh);
                if (rests) return ship.Route != 0;
                pace = FigureModels.Tired(model.Pace);
            }
            else if (isCharging && ++ship.CrewSteps >= model.Stamina && model.Stamina > 0)
            {
                (ship.CrewSteps, ship.CrewState) = (0, Resting);
                return ship.Route != 0;
            }
            return walking.Walk(ship, pace);
        }
    }
}
