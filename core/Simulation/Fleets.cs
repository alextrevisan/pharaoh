using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The armies that come by the river. The transports take their soldiers to the closest free water to a landing place of the
    /// map and leave. The warships go up and down, throw spears at the soldiers and boats in reach, ram the boats, and leave after some months.
    /// </summary>
    internal class Fleets(CityScene scene, Walking walking, Combat combat, Invasions invasions)
    {
        public const int Transport = FigureType.EnemyTransport, Warship = FigureType.EnemyWarship, EgyptianWarship = FigureType.EgyptianWarship, EgyptianTransport = FigureType.EgyptianTransport;

        public const FigureAction Sinking = Combat.Dying, Waiting = (FigureAction)8, Hunting = (FigureAction)10, Landing = (FigureAction)13,
            Patrolling = (FigureAction)17, Leaving = (FigureAction)18;
        private const int MostPeople = 150, PeopleInShip = 16, StepsPerPlace = 10, WarshipPlaces = 25 * StepsPerPlace, TransportPlaces = 40 * StepsPerPlace;
        private const int Frames = 12, StepsPerImage = 3;
        private const int ShortestPatrol = 75, PatrolSpread = 30, StepsToChase = 50, MonthsHere = 4;
        public const int StepsBetweenBlows = 15;
        private const int LoadedTransport = 25, Soldier = 17, OurWarship = 15, EmptyTransport = 10, OtherBoat = 5, Anywhere = 228;
        // How much of a blow is lost by the angle between the two boats, in eighths of a turn.
        private static readonly int[] Softening = [5, 3, 1, 2, 4, 2, 1, 3];

        private const int Egypt = 12; // among the nations of the enemies

        private readonly SavedCity _city = scene.City;

        /// <summary>The soldiers of the event with this number are on land.</summary>
        public event Action<int>? Landed;

        public static bool IsWarship(int type)   => type is Warship or EgyptianWarship;
        public static bool IsTransport(int type) => type is Transport or EgyptianTransport;
        public static bool Has(int type)         => IsWarship(type) || IsTransport(type);
        /// <summary>The warships of the enemy go after it.</summary>
        private static bool IsPrey(int type)     => type is Fishing.Boat or Ships.Ship || Navy.Has(type);

        /// <summary>What is left of a blow when a ship rams another.</summary>
        public static int Soften(int attack, Figure ship, Figure other) => attack / Softening[(ship.Facing - other.Facing + Softening.Length) % Softening.Length];

        /// <summary>The ships of an event arrive. False if they have nowhere to come from or to go to.</summary>
        public bool Arrive(ScenarioEvent each)
        {
            var landings = _city.Scenario.LandingPoints;
            if (invasions.PointFor(each.Route) is not { } point || !scene.Map.CanSail(point.X, point.Y) || landings.Count == 0) return false;

            bool isForeign = each.Item == (int)ArmyKind.Foreign;
            for (int i = 0; i < each.Warships; i++)
                if (Bring(isForeign ? Warship : EgyptianWarship, i * WarshipPlaces) is { } warship) warship.MonthHere = (byte)_city.CurrentMonth;

            var landing  = landings[scene.Random.Next(landings.Count)];
            int left     = Math.Min(MostPeople, each.Amount);
            for (int i = 0; left > 0; i++, left -= PeopleInShip)
            {
                if (Bring(isForeign ? Transport : EgyptianTransport, i * TransportPlaces) is not { } ship) break;
                ship.Landing     = landing;
                ship.HasTroops   = true;
                ship.Troops      = (Math.Min(PeopleInShip, left), i, NationOf(each), each.AttackKind, each.Number);
            }
            return true;

            Figure? Bring(int type, int wait)
            {
                if (Nearest(scene.Map, point, IsFreeWater) is not { } at || walking.Appear(type, at, Waiting) is not { } ship) return null;
                ship.Oppose();
                ship.IsBoat   = true;
                ship.IsHidden = true;
                ship.Wait     = wait + StepsPerPlace;
                ship.Life     = ship.MostLife = combat.ModelOf(type).Strength;
                ship.Direction = (byte)invasions.SideToward(point);
                return ship;
            }
        }

        public void Move(Figure ship)
        {
            ship.Frame = (byte)((ship.Frame + 1) % Frames);
            if (ship.Life <= 0 && ship.Action != Sinking)
            {
                (ship.Action, ship.Wait) = (Sinking, 0);
                combat.Tell(ship, Cry.Death);
            }
            if (ship.Action == Sinking)
            {
                Sink(ship, Fighters.SinkingOf(ship.Type, _city.Scenario.Enemy));
                if (ship.Wait >= StepsToSink) _city.FigureStore.Delete(ship);
                return;
            }

            bool moves = IsWarship(ship.Type) ? Fight(ship) : Carry(ship);
            if (!ship.InUse) return;
            int nation = _city.Scenario.Enemy;
            ship.Image = moves ? Fighters.WalkOf(ship.Type, nation)!.Value + ship.Facing + Paths.Directions.Length * (ship.Frame / StepsPerImage)
                : Fighters.StillOf(ship.Type, nation) + ship.Facing;
        }

        private int NationOf(ScenarioEvent each) => each.Item == (int)ArmyKind.Foreign ? _city.Scenario.Enemy : Egypt;

        // ---- Sinking, of any boat

        public const int StepsToSink = 128;
        private const int SinkingFrames = 11, BubbleFrames = 23;

        /// <summary>Another step of a boat that goes down, and then of the bubbles over it.</summary>
        public static void Sink(Figure boat, int firstImage)
        {
            boat.Wait++;
            int frame  = boat.Wait / StepsPerImage;
            boat.Image = frame < SinkingFrames ? firstImage + frame
                : Fighters.Bubbles + Math.Min(boat.Wait - SinkingFrames * StepsPerImage, BubbleFrames - 1);
        }

        // ---- Transports

        private bool Carry(Figure ship)
        {
            switch (ship.Action)
            {
                case Waiting:
                    ship.IsHidden = false;
                    if (--ship.Wait > 0) return false;
                    ship.Wait = 0;
                    if (!ship.HasTroops) Head(ship, _city.Scenario.RiverExit, Patrolling);
                    else if (Nearest(scene.Map, ship.Landing, IsFreeWater) is not { } water || !Head(ship, water, Landing)) ship.Life = 0;
                    return false;
                case Landing:
                    if (Sail(ship)) return true;
                    Unload(ship);
                    return false;
                default:
                    if (Sail(ship)) return true;
                    if (ship.At == _city.Scenario.RiverExit) ship.Life = 0;
                    else Head(ship, _city.Scenario.RiverExit, Patrolling);
                    return false;
            }
        }

        private void Unload(Figure ship)
        {
            var (people, _, nation, attackKind, number) = ship.Troops;
            ship.HasTroops = false;
            ship.Action    = Waiting;
            ship.Wait      = StepsPerPlace;
            if (Nearest(scene.Map, ship.Landing, invasions.IsFree) is not { } land) return;
            ship.Wait = invasions.Land(nation == Egypt ? ArmyKind.Egyptian : ArmyKind.Foreign, people, land, attackKind, number);
            Landed?.Invoke(number);
        }

        // ---- Warships

        private bool Fight(Figure ship)
        {
            if (ship.Action == Waiting)
            {
                if (--ship.Wait > 0) return false;
                ship.Wait     = 0;
                ship.IsHidden = false;
                Head(ship, _city.Scenario.RiverEntry, Patrolling);
                return false;
            }
            if (ship.Action != Leaving && (ship.MonthHere + MonthsHere) % CityClock.MonthsPerYear == _city.CurrentMonth) Head(ship, _city.Scenario.RiverExit, Leaving);
            if (ship.Action == Leaving)
            {
                if (Sail(ship, isFast: true)) return true;
                _city.FigureStore.Delete(ship);
                return false;
            }

            combat.Throw(ship, () => Choose(ship, combat.ModelOf(ship).Range));
            if (ship.Action == Hunting) return Hunt(ship);
            if (++ship.Wait >= ShortestPatrol + scene.Random.Next(PatrolSpread)) (ship.Action, ship.Wait) = (Hunting, StepsToChase);
            if (Sail(ship, isFast: true)) return true;
            Head(ship, NextStop(ship.At), Patrolling);
            return false;
        }

        /// <summary>From the entry to a landing place, then to the end of the river and back.</summary>
        private (int X, int Y) NextStop((int X, int Y) at)
        {
            var scenario = _city.Scenario;
            var landing  = scenario.LandingPoints.Select(point => Nearest(scene.Map, point, scene.Map.CanSail)).FirstOrDefault();
            return at == scenario.RiverEntry ? landing ?? scenario.RiverExit : at == landing ? scenario.RiverExit : scenario.RiverEntry;
        }

        /// <summary>How much it is worth to go after someone, in cells of distance, or zero for those who are left alone.</summary>
        private static int WorthOf(Figure other) =>
            other is not { InUse: true, IsHidden: false } || other.Action == Sinking ? 0
            : Army.IsSoldier(other.Type) ? Soldier
            : other.Type switch
            {
                Navy.Transport          => other.HasTroops ? LoadedTransport : EmptyTransport,
                Navy.Warship            => OurWarship,
                Fishing.Boat or Ships.Ship => OtherBoat,
                _                       => 0,
            };

        /// <summary>The one most worth going after. Soldiers only count within the reach of the spears.</summary>
        private Figure? Choose(Figure ship, int reach)
        {
            int range = combat.ModelOf(ship).Range, best = -reach;
            Figure? chosen = null;
            foreach (var other in _city.Figures())
            {
                int worth = WorthOf(other);
                if (worth == 0) continue;
                int distance = Combat.Distance(ship.At, other.At);
                if (distance > (IsPrey(other.Type) ? reach : range) || worth - distance <= best) continue;
                (chosen, best) = (other, worth - distance);
            }
            return chosen;
        }

        /// <summary>Stays where it is to shoot at soldiers, and goes after the boats.</summary>
        private bool Hunt(Figure ship)
        {
            if (++ship.Wait >= StepsToChase || !_city.Figure(ship.Prey).InUse)
            {
                ship.Wait = 0;
                var prey = Choose(ship, Anywhere);
                if (prey is { } soldier && !IsPrey(soldier.Type))
                {
                    ship.Prey = soldier.Id;
                    _city.FigureStore.ClearRoute(ship);
                    return false;
                }
                if (prey is not { } boat || !walking.Sail(ship, boat.At))
                {
                    ship.Prey = 0;
                    Head(ship, NextStop(ship.At), Patrolling);
                    return false;
                }
                ship.Prey = boat.Id;
            }
            var target = _city.Figure(ship.Prey);
            if (target.Type != Ships.Ship) Ram(ship, target);
            return IsPrey(target.Type) && Sail(ship);
        }

        private void Ram(Figure ship, Figure boat)
        {
            if (ship.BlowWait > 0)
            {
                ship.BlowWait--;
                return;
            }
            if (Combat.Distance(ship.At, boat.At) > 1) return;
            boat.Life    -= Soften(combat.ModelOf(ship).Attack, ship, boat);
            ship.BlowWait = StepsBetweenBlows;
        }

        // ---- Ways

        private bool Head(Figure ship, (int X, int Y) to, FigureAction action)
        {
            (ship.Action, ship.Wait) = (action, 0);
            if (walking.Sail(ship, to)) return true;
            _city.FigureStore.ClearRoute(ship);
            return false;
        }

        /// <summary>True while it has where to go.</summary>
        private bool Sail(Figure ship, bool isFast = false)
        {
            int pace = combat.ModelOf(ship).Pace;
            return walking.Walk(ship, isFast ? FigureModels.TwiceAsFast(pace) : pace);
        }

        private bool IsFreeWater(int x, int y) => scene.Map.CanSail(x, y) && !_city.FiguresAt(x, y).Any();

        /// <summary>The cell of the map like that which is closest to another.</summary>
        public static (int X, int Y)? Nearest(CityMap map, (int X, int Y) to, Func<int, int, bool> isGood)
        {
            for (int reach = 0; reach < map.Size; reach++)
                foreach (var at in Ring(to, reach))
                    if (map.Contains(at.X, at.Y) && isGood(at.X, at.Y)) return at;
            return null;
        }

        private static IEnumerable<(int X, int Y)> Ring((int X, int Y) around, int reach) =>
            from y in Enumerable.Range(around.Y - reach, 2 * reach + 1)
            from x in Enumerable.Range(around.X - reach, 2 * reach + 1)
            where Combat.Distance((x, y), around) == reach
            select (x, y);
    }
}
