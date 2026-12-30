using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The ships of the cities with an open sea route. They come down the river to a free dock, or wait for one, stay while
    /// the dockers have something to do and go on to the next dock until there are no more.
    /// </summary>
    internal class Ships(CityScene scene, Walking walking, Trade trade)
    {
        public const int Ship = FigureType.TradeShip;
        /// <summary>Loads each ship brings, and as many that it may take.</summary>
        public const int Capacity = 12;

        public const FigureAction Choosing = (FigureAction)8, Arriving = (FigureAction)9, Moored = (FigureAction)10,
            GoingToQueue = (FigureAction)11, InQueue = (FigureAction)12, Leaving = (FigureAction)13;
        private const int SailingImage = 7229, SinkingImage = 7261, StillImage = 7272, StepsPerImage = 3, Frames = 12;
        private const int DaysBetween = 30, FirstWait = 10, StepsToChoose = 20, StepsInQueue = 40, IdleSteps = 10, LongestQueue = 2;
        // The side a ship looks to at each dock, and in the queue.
        private static readonly byte[] SideAtDock = [2, 4, 6, 0];
        private const byte SideInQueue = 1;
        private const int CannotReach = 114; // a message

        private readonly SavedCity _city = scene.City;
        private bool _isBlocked;

        /// <summary>The number of a message about what happened.</summary>
        public event Action<int>? Announced;

        /// <summary>A day passes.</summary>
        public void Update()
        {
            if (!_city.Scenario.HasRiver || !DocksOf(_city).Any(IsOpen)) return;
            if (trade.Sender(isBySea: true, DaysBetween) is not { } sender
                || walking.Appear(Ship, _city.Scenario.RiverEntry, Choosing) is not { } ship) return;
            ship.IsBoat    = true;
            ship.TradeCity = (byte)sender.City.Number;
            ship.Trader    = (byte)_city.NewTrader();
            ship.Amount    = Capacity;
            ship.Wait      = FirstWait;
            ship.Image     = StillImage + ship.Facing;
            sender.City.SetTrader(sender.Slot, ship.Id);
        }

        /// <summary>The docks that ships know, working or not.</summary>
        private static Building[] DocksOf(SavedCity city) =>
            city.Buildings().Where(b => b.Type == BuildingCatalog.Dock).Take(Shore.MostDocks).ToArray();

        private static bool IsOpen(Building dock) => dock is { InUse: true, Type: BuildingCatalog.Dock, Workers: > 0, HasRiver: true };

        /// <summary>The ship is at the dock, where the dockers can get to it.</summary>
        public static bool IsAt(Figure ship) => ship is { InUse: true, Type: Ship, Action: Moored };

        public void Move(Figure ship)
        {
            switch (ship.Action)
            {
                case Combat.Dying:
                    if (ship.Wait == 0) LeaveDock(ship);
                    Fleets.Sink(ship, SinkingImage);
                    if (ship.Wait >= Fleets.StepsToSink) trade.Dismiss(ship);
                    break;
                case Choosing:
                    if (++ship.Wait > StepsToChoose) GoOn(ship);
                    break;
                case Arriving when !IsExpected(ship):
                    GoOn(ship);
                    break;
                case Arriving:
                    if (Sail(ship)) return;
                    var dock = _city.Building(ship.Target);
                    (ship.Action, ship.Wait, ship.IdleSteps) = (Moored, 0, 0);
                    _isBlocked = false;
                    Stay(ship, SideAtDock[dock.Side]);
                    break;
                case Moored:
                    if (!IsExpected(ship)) GoOn(ship);
                    else if (HaveFinished(_city.Building(ship.Target)) && ++ship.IdleSteps >= IdleSteps) TryNextDock(ship);
                    break;
                case GoingToQueue:
                    if (Sail(ship)) return;
                    (ship.Action, ship.Wait) = (InQueue, 0);
                    Stay(ship, SideInQueue);
                    break;
                case InQueue:
                    if (++ship.Wait <= StepsInQueue) return;
                    ship.Wait = 0;
                    if (!GoToDock(ship) && !DocksOf(_city).Skip(ship.Tries).Any(IsOpen)) Leave(ship);
                    break;
                default:
                    if (!Sail(ship)) trade.Dismiss(ship);
                    break;
            }
        }

        private bool IsExpected(Figure ship) => _city.Building(ship.Target) is var dock && IsOpen(dock) && dock.Ship == ship.Id;

        private bool HaveFinished(Building dock) => Enumerable.Range(0, Docks.Most).Select(dock.Docker).Where(id => id != 0)
            .Select(_city.Figure).All(docker => !docker.InUse || docker.Action == Docks.Idle);

        private void TryNextDock(Figure ship)
        {
            var dock  = _city.Building(ship.Target);
            dock.Ship = 0;
            ship.Tries = (byte)(Array.FindIndex(DocksOf(_city), each => each.Id == ship.Target) + 1);
            GoOn(ship);
        }

        private void GoOn(Figure ship)
        {
            ship.Wait = 0;
            LeaveDock(ship);
            if (!GoToDock(ship) && !GoToQueue(ship)) Leave(ship);
        }

        private void LeaveDock(Figure ship)
        {
            foreach (var each in DocksOf(_city).Where(dock => dock.Ship == ship.Id))
            {
                var dock  = each;
                dock.Ship = 0;
            }
        }

        private bool GoToDock(Figure ship)
        {
            foreach (var each in DocksOf(_city).Skip(ship.Tries).Where(dock => IsOpen(dock) && dock.Ship == 0))
            {
                var dock = each;
                if (Shore.BerthOf(scene.Map, dock.X, dock.Y, dock.Size) is not { } berth || !walking.Sail(ship, berth))
                {
                    if (!_isBlocked) Announced?.Invoke(CannotReach);
                    _isBlocked = true;
                    continue;
                }
                (dock.Ship, ship.Target, ship.Action) = (ship.Id, dock.Id, Arriving);
                return true;
            }
            return false;
        }

        /// <summary>Waits behind the ship of some dock, first right behind it.</summary>
        private bool GoToQueue(Figure ship)
        {
            for (int place = 1; place <= LongestQueue; place++)
                foreach (var dock in DocksOf(_city).Skip(ship.Tries).Where(IsOpen))
                {
                    var at = Shore.QueueOf(dock.X, dock.Y, dock.Side, place, dock.Size);
                    if (!scene.Map.Contains(at.X, at.Y) || _city.FiguresAt(at.X, at.Y).Any() || !walking.Sail(ship, at)) continue;
                    ship.Action = GoingToQueue;
                    return true;
                }
            return false;
        }

        private void Leave(Figure ship)
        {
            if (walking.Sail(ship, _city.Scenario.RiverExit)) ship.Action = Leaving;
            else trade.Dismiss(ship);
        }

        private bool Sail(Figure ship)
        {
            if (!walking.Walk(ship)) return false;
            ship.Frame = (byte)((ship.Frame + 1) % Frames);
            ship.Image = SailingImage + ship.Facing + Paths.Directions.Length * (ship.Frame / StepsPerImage);
            return true;
        }

        private static void Stay(Figure ship, byte side)
        {
            ship.Frame     = 0;
            ship.Direction = side;
            ship.Image     = StillImage + side;
        }
    }
}
