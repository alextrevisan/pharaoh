using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Who waits for the boat of a landing, first come, first served.</summary>
    internal readonly struct FerryQueue(byte[] records, int id)
    {
        public const int RecordSize = 224, Count = 50;
        private const int Places = 50, FirstPlace = 20;

        public int Id => id;
        public bool InUse   { get => Get(0) != 0; set => Set(0, value ? 1 : 0); }
        private int First   { get => Get(4); set => Set(4, value); }
        private int End     { get => Get(8); set => Set(8, value); }
        public int Building { get => Get(220); set => Set(220, value); }
        public int Length => (End - First + Places) % Places;

        public void Start(int building)
        {
            records.AsSpan(id * RecordSize, RecordSize).Clear();
            Set(12, Places);
            InUse    = true;
            Building = building;
        }

        public bool Add(int figure)
        {
            if (Length == Places - 1) return false;
            Set(FirstPlace + End * sizeof(int), figure);
            End = (End + 1) % Places;
            return true;
        }

        public int Take()
        {
            int figure = Get(FirstPlace + First * sizeof(int));
            First = (First + 1) % Places;
            return figure;
        }

        public bool Has(int figure)
        {
            for (int i = First; i != End; i = (i + 1) % Places)
                if (Get(FirstPlace + i * sizeof(int)) == figure) return true;
            return false;
        }

        private int Get(int at) => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + at));
        private void Set(int at, int value) => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + at), value);
    }

    /// <summary>Who is in the boat.</summary>
    internal readonly struct FerryLoad(byte[] records, int id)
    {
        public const int RecordSize = 44, Count = 50, Seats = 4;
        private const int Places = 10, Nobody = -1;

        public int Id => id;
        public bool InUse { get => records[id * RecordSize] != 0; set => records[id * RecordSize] = value ? (byte)1 : (byte)0; }

        public int this[int seat]
        {
            get => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + 4 + seat * sizeof(int)));
            set => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + 4 + seat * sizeof(int)), value);
        }

        public void Empty()
        {
            for (int seat = 0; seat < Places; seat++) this[seat] = Nobody;
        }

        public bool Has(int figure)
        {
            for (int seat = 0; seat < Seats; seat++)
                if (this[seat] == figure) return true;
            return false;
        }
    }

    /// <summary>
    /// The ferries. Each landing has a boat that goes to the other one, with up to four people, and comes back. Those who
    /// come to live in the city, or leave it, have boats of their own and need no workers.
    /// </summary>
    internal class Ferries(CityScene scene, Walking walking)
    {
        public const int Boat = FigureType.FerryBoat;

        private const FigureAction Sinking = (FigureAction)4, Aboard = (FigureAction)6, InQueue = (FigureAction)7, New = (FigureAction)8, Going = (FigureAction)9,
            ComingBack = (FigureAction)10, Moored = (FigureAction)11, BackHome = (FigureAction)12, Loading = (FigureAction)13, Across = (FigureAction)14;
        private const int SailingImage = 7819;
        private const int SinkingImage = 7851, StillImage = 7862, Frames = 12, StepsPerImage = 3, StepsToLeave = 100, LongestParty = 30;

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        private IEnumerable<Building> Landings => _city.Buildings().Where(b => b.Type == BuildingCatalog.Ferry);
        private Building? OtherOf(Building landing) => landing.Other > 0 && _city.Building(landing.Other) is { InUse: true, Type: BuildingCatalog.Ferry } other ? other : null;
        private FerryQueue QueueOf(Building landing) => _city.FerryQueue(landing.FerryQueue);

        /// <summary>The corner of the landing in the cell, if it lost the other one.</summary>
        public (int X, int Y)? AloneAt(int x, int y) =>
            _city.Building(_city.BuildingAt(x, y)) is { InUse: true, Type: BuildingCatalog.Ferry } landing && OtherOf(landing) == null ? (landing.X, landing.Y) : null;

        public void Join((int X, int Y) one, (int X, int Y) other)
        {
            var (a, b) = (_city.Building(_city.BuildingAt(one.X, one.Y)), _city.Building(_city.BuildingAt(other.X, other.Y)));
            if (a.Type != BuildingCatalog.Ferry || b.Type != BuildingCatalog.Ferry || a.Id == b.Id) return;
            (a.Other, b.Other) = (b.Id, a.Id);
            Update();
        }

        /// <summary>Opens and closes the ways across, by who works and what is still there.</summary>
        public void Update()
        {
            FerryLanes.Close(_map);
            for (int i = 1; i < FerryQueue.Count; i++)
                if (_city.FerryQueue(i) is { InUse: true } queue && _city.Building(queue.Building) is var owner
                    && (owner is not { InUse: true, Type: BuildingCatalog.Ferry } || owner.FerryQueue != i))
                {
                    Dismiss(queue);
                    queue.InUse = false;
                }
            foreach (var each in Landings.ToArray())
            {
                var landing = each;
                if (landing.FerryQueue == 0 || !QueueOf(landing).InUse) landing.FerryQueue = (byte)NewQueue(landing.Id);
                if (OtherOf(landing) is not { } other)
                {
                    if (landing.Other > 0) landing.Other = -1;
                }
                else
                {
                    bool works = landing.Workers > 0 && other.Workers > 0;
                    // There is one way for both, and the first of them opens it.
                    if (FerryLanes.Between(_map, (landing.X, landing.Y), (other.X, other.Y)) is { } lane) FerryLanes.Open(_map, lane, works);
                    if (works) continue;
                }
                if (landing.FerryQueue != 0) Dismiss(QueueOf(landing));
            }
        }

        private int NewQueue(int building)
        {
            for (int i = 1; i < FerryQueue.Count; i++)
            {
                var queue = _city.FerryQueue(i);
                if (queue.InUse) continue;
                queue.Start(building);
                return i;
            }
            return 0;
        }

        private void Dismiss(FerryQueue queue)
        {
            while (queue.Length > 0)
                if (_city.Figure(queue.Take()) is { InUse: true, Action: InQueue } figure) Resume(figure);
        }

        /// <summary>A day passes in the landings: those with workers and no boat make one.</summary>
        public void Work()
        {
            foreach (var each in Landings.Where(b => b.HasRoad && b.Workers > 0 && b.Other > 0).ToArray())
            {
                var landing = each;
                int staff = StaffOf(landing);
                if (++landing.DaysToBoat <= (staff >= 100 ? 3 : staff >= 75 ? 7 : staff >= 50 ? 15 : staff >= 25 ? 29 : -1)) continue;
                landing.DaysToBoat = 0;
                if (landing.Walker > 0 && _city.Figure(landing.Walker) is { InUse: true, Type: Boat } old && old.Building == landing.Id) continue;
                landing.Walker = 0;
                if (NewLoad() is not { } load || Shore.BerthOf(_map, landing.X, landing.Y, landing.Size) is not { } berth || walking.Appear(Boat, berth, New) is not { } boat) continue;
                load.InUse = true;
                load.Empty();
                boat.IsBoat    = true;
                boat.Building  = landing.Id;
                boat.FerryLoad = load.Id;
                boat.Image     = StillImage;
                landing.Walker = boat.Id;
            }
        }

        private int StaffOf(Building building) => building.Workers * 100 / Math.Max(1, scene.Models[building.Type].Employees);

        private FerryLoad? NewLoad() => Enumerable.Range(1, FerryLoad.Count - 1).Select(_city.FerryLoad).Where(load => !load.InUse).FirstOrNull();

        // ---- Passengers

        /// <summary>Someone who waits for a boat or is in one, and does nothing else.</summary>
        public bool Holds(Figure figure)
        {
            bool isLeader = !IsTail(figure);
            for (int i = 0; i < LongestParty && IsTail(figure); i++) figure = _city.Figure(figure.Follows);
            return IsHeld(figure) && (isLeader || figure.Action == Aboard);
        }

        private static bool IsTail(Figure figure) => figure is { InUse: true, Type: Caravans.Donkey or Food.Boy or Monuments.Puller or Monuments.Sled, Follows: > 0 };

        private bool IsHeld(Figure figure) => figure.Action switch
        {
            InQueue => Enumerable.Range(1, FerryQueue.Count - 1).Select(_city.FerryQueue).Any(queue => queue.InUse && queue.Has(figure.Id)),
            Aboard  => Enumerable.Range(1, FerryLoad.Count - 1).Select(_city.FerryLoad).Any(load => load.InUse && load.Has(figure.Id)),
            _       => false,
        };

        /// <summary>
        /// Whoever is about to get into a landing to cross the river stops there and waits. False for everybody else, who
        /// may go on.
        /// </summary>
        public bool Stop(Figure figure)
        {
            if (FigureType.CrossingOf(figure.Type) != Crossing.Ferry) return false;
            var at = figure.At;
            if (_map.IsLanding(at.X, at.Y)) return false;
            int landing = 0;
            for (int step = figure.RouteStep; step < figure.RouteLength; step++)
            {
                var side = Paths.Directions[_city.RouteDirection(figure, step) % Paths.Directions.Length];
                at = (at.X + side.X, at.Y + side.Y);
                if (!_map.Contains(at.X, at.Y)) return false;
                if (landing == 0)
                {
                    if (!_map.IsLanding(at.X, at.Y)) return false;
                    landing = _city.BuildingAt(at.X, at.Y);
                }
                else if (!_map.IsLanding(at.X, at.Y)) break;
            }
            var from = _city.Building(landing);
            // Water that is no way across any more was one when it left.
            if ((_map.TerrainAt(at.X, at.Y) & Terrain.Water) == 0 || _map.IsLanding(at.X, at.Y)) return false;
            if (!_map.OpenLanes.Contains(at))
            {
                Reroute(figure);
                return !figure.InUse || figure.RouteStep >= figure.RouteLength;
            }
            if (from.FerryQueue == 0 || !QueueOf(from).Add(figure.Id)) return true; // stands there until there is room
            figure.ActionBefore = figure.Action;
            figure.Action       = InQueue;
            _city.ClearRoute(figure);
            if (_city.Figure(from.Walker) is { InUse: true, Type: Boat } boat) boat.Wait = 0;
            return true;
        }

        private void Resume(Figure figure)
        {
            figure.Action = figure.ActionBefore;
            Reroute(figure);
        }

        /// <summary>Goes on to where it was going. Without a way there it is lost, with what it carries.</summary>
        private void Reroute(Figure figure)
        {
            figure.Progress = Figure.CellLength;
            var to = figure.Destination;
            if (!walking.Head(figure, to, onRoads: true) && !walking.Head(figure, to)) _city.DeleteFigure(figure);
        }

        /// <summary>The figure and all those that walk behind it.</summary>
        private Figure[] PartyOf(Figure leader)
        {
            var party = new List<Figure> { leader };
            var tails = _city.Figures().Where(IsTail).ToArray();
            for (int i = 0; i < party.Count; i++) party.AddRange(tails.Where(tail => tail.Follows == party[i].Id && party.All(f => f.Id != tail.Id)));
            return party.ToArray();
        }

        private void Load(Figure boat, Building landing)
        {
            var queue = QueueOf(landing);
            var load  = _city.FerryLoad(boat.FerryLoad);
            for (int seat = 0; seat < FerryLoad.Seats && queue.Length > 0; seat++)
            {
                if (_city.Figure(queue.Take()) is not { InUse: true, Action: InQueue } figure) continue;
                load[seat]    = figure.Id;
                figure.Action = Aboard;
                foreach (var each in PartyOf(figure))
                {
                    var one = each;
                    one.Image = 0;
                    _city.Lift(one);
                }
            }
        }

        private void Unload(Figure boat, Building landing)
        {
            var load = _city.FerryLoad(boat.FerryLoad);
            for (int seat = 0; seat < FerryLoad.Seats; seat++)
            {
                int id = load[seat];
                load[seat] = -1;
                if (id <= 0 || _city.Figure(id) is not { InUse: true, Action: Aboard } figure) continue;
                var at = landing.HasRoad ? landing.Road : Paths.RoadBeside(_map, landing.X, landing.Y, landing.Size) ?? (landing.X, landing.Y);
                foreach (var each in PartyOf(figure))
                {
                    var one = each;
                    one.Previous = at;
                    one.Fine     = (at.X * Figure.CellLength, at.Y * Figure.CellLength);
                    one.Progress = Figure.CellLength;
                    _city.MoveFigure(one, at);
                }
                Resume(figure);
            }
        }

        // ---- Boats

        /// <summary>Draws a boat under way.</summary>
        public static void ShowSailing(Figure figure) => figure.Image = SailingImage + figure.Facing + Paths.Directions.Length * (figure.Frame / StepsPerImage);

        public void Move(Figure boat)
        {
            if (boat.Action == Sinking)
            {
                Fleets.Sink(boat, SinkingImage);
                if (boat.Wait >= Fleets.StepsToSink) _city.DeleteFigure(boat);
                return;
            }
            boat.Frame = (byte)((boat.Frame + 1) % Frames);
            var home = _city.Building(boat.Building);
            if (home is not { InUse: true, Type: BuildingCatalog.Ferry } || home.Walker != boat.Id || OtherOf(home) is not { } other)
            {
                Sink(boat);
                return;
            }
            Act(boat, home, other);
            if (boat.Action == Sinking) return;
            if (boat.Action is Going or ComingBack) ShowSailing(boat);
            else boat.Image = StillImage + boat.Facing;
        }

        private void Act(Figure boat, Building home, Building other)
        {
            bool works = home.Workers > 0 && other.Workers > 0;
            switch (boat.Action)
            {
                case New:
                    if (works) boat.Action = BackHome;
                    else Sink(boat);
                    break;
                case Moored:
                    if (!works) Sink(boat);
                    else if (IsTimeToLeave(boat, home, other) && Shore.BerthOf(_map, other.X, other.Y, other.Size) is { } berth)
                    {
                        var from = boat.At;
                        if (!walking.Sail(boat, berth)) break;
                        Load(boat, home);
                        (boat.Action, boat.Target, boat.Source, boat.Wait) = (Going, other.Id, from, 0);
                    }
                    break;
                case Going:
                    if (!Sail(boat, home)) boat.Action = Across;
                    break;
                case Across:
                    Unload(boat, other);
                    boat.Action = Loading;
                    break;
                case Loading:
                    if (works) Load(boat, other);
                    walking.Sail(boat, boat.Source);
                    (boat.Action, boat.Target, boat.Wait) = (ComingBack, home.Id, 0);
                    break;
                case ComingBack:
                    if (!Sail(boat, home)) boat.Action = BackHome;
                    break;
                case BackHome:
                    Unload(boat, home);
                    boat.Stand();
                    boat.Action = Moored;
                    break;
            }
        }

        /// <summary>With four people, after a while with fewer, or together with the boat of the other side.</summary>
        private bool IsTimeToLeave(Figure boat, Building home, Building other)
        {
            int waiting = QueueOf(home).Length;
            if (waiting > 0 && ++boat.Wait > StepsToLeave || waiting >= FerryLoad.Seats) return true;
            return _city.Figure(other.Walker) is { InUse: true, Type: Boat, Action: Going };
        }

        /// <summary>Slower the fewer workers there are. False on arrival.</summary>
        private bool Sail(Figure boat, Building home)
        {
            int rests = (100 - StaffOf(home)) / 10;
            if (rests <= 1) return walking.Walk(boat);
            if (++boat.Wait % rests != 0) return walking.Walk(boat);
            if (boat.Wait > StepsToLeave) boat.Wait = 0;
            return true;
        }

        private void Sink(Figure boat)
        {
            var load = _city.FerryLoad(boat.FerryLoad);
            for (int seat = 0; seat < FerryLoad.Seats; seat++)
                if (load[seat] > 0 && _city.Figure(load[seat]) is { InUse: true, Action: Aboard } figure)
                    foreach (var each in PartyOf(figure)) _city.DeleteFigure(each);
            load.InUse = false;
            _city.ClearRoute(boat);
            (boat.Action, boat.Wait) = (Sinking, 0);
        }
    }
}
