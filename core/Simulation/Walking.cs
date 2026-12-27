using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Moves figures one step at a time: along a path, in a straight line or wandering on the roads.</summary>
    internal class Walking(CityScene scene)
    {
        internal const int Frames = 12;
        private const int RoamReach = 8, RoadSearch = 6, DoorReach = 2;
        private const int LongestCircuit = 1500; // in steps, and from there it takes the shortest way back

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        /// <summary>Those who walk to a landing wait there for the boat.</summary>
        public Ferries? Ferries { private get; set; }

        /// <summary>Starts a figure standing in a cell.</summary>
        public Figure? Appear(int type, (int X, int Y) at, FigureAction action)
        {
            if (_city.NewFigure() is not { } figure) return null;
            figure.Type     = type;
            figure.Previous = figure.Source = figure.Destination = at;
            _city.MoveFigure(figure, at);
            figure.Fine     = (at.X * Figure.CellLength, at.Y * Figure.CellLength);
            figure.Action   = action;
            figure.Progress = Figure.CellLength;
            return figure;
        }

        /// <summary>Next image of a walk of 12 frames in 8 directions.</summary>
        public static void Animate(Figure figure, int firstImage, int frames = Frames)
        {
            figure.Frame = (byte)((figure.Frame + 1) % frames);
            figure.Image = firstImage + figure.Facing + Paths.Directions.Length * figure.Frame;
        }

        /// <summary>Traces the way there. False, staying put, if there is none.</summary>
        public bool Head(Figure figure, (int X, int Y) to, bool onRoads = false) =>
            Head(figure, to, (x, y) => (x, y) == to && (_map.TerrainAt(x, y) & Terrain.OpenSite) != 0 || Paths.CanWalk(_map, x, y, onRoads, Paths.CrossingOf(figure.Type)));

        /// <summary>The same to a cell that nobody can walk through, such as one with a tree.</summary>
        public bool Enter(Figure figure, (int X, int Y) to) =>
            Head(figure, to, (x, y) => (x, y) == to || Paths.CanWalk(_map, x, y, by: Paths.CrossingOf(figure.Type)));

        /// <summary>The same by water.</summary>
        public bool Sail(Figure figure, (int X, int Y) to) => Head(figure, to, _map.CanSail);

        /// <summary>The same through the cells that whoever walks can pass.</summary>
        public bool Head(Figure figure, (int X, int Y) to, Func<int, int, bool> canPass)
        {
            figure.Destination = to;
            if (Paths.Find(_map, figure.At, to, canPass) is not { } path || !_city.SetRoute(figure, path)) return false;
            figure.Progress = Figure.CellLength;
            return true;
        }

        /// <summary>Starts a way already traced. False if it is too long.</summary>
        public bool Follow(Figure figure, (int X, int Y) to, byte[] way)
        {
            figure.Destination = to;
            if (!_city.SetRoute(figure, way)) return false;
            figure.Progress = Figure.CellLength;
            return true;
        }

        /// <summary>The cell that a figure in the middle of another is about to enter, and the way it is, or null.</summary>
        public ((int X, int Y) At, int Side)? NextCell(Figure figure)
        {
            if (!IsAtCrossing(figure) || figure.Route == 0 || figure.RouteStep >= figure.RouteLength) return null;
            int side = _city.RouteDirection(figure) % Paths.Directions.Length;
            return ((figure.At.X + Paths.Directions[side].X, figure.At.Y + Paths.Directions[side].Y), side);
        }

        /// <summary>Walks along the traced path. False when it ends.</summary>
        public bool Walk(Figure figure)
        {
            if (figure.Progress >= Figure.CellLength - 1)
            {
                if (figure.Route == 0 || figure.RouteStep >= figure.RouteLength) return false;
                if (Ferries?.Stop(figure) == true) return true;
                Turn(figure, _city.RouteDirection(figure));
            }
            else figure.Progress++;
            Step(figure);
            return true;
        }

        /// <summary>The same for who goes faster or slower than people, with the pace in twelfths of theirs. False when the path ends.</summary>
        public bool Walk(Figure figure, int pace)
        {
            const int usual = 12;
            int step = _city.CurrentStep;
            for (int i = step * pace / usual; i < (step + 1) * pace / usual; i++)
                if (!Walk(figure)) return false;
            return true;
        }

        /// <summary>Walks into the cell next to it that another figure has just left. False if it is already there.</summary>
        public bool Trail(Figure figure, (int X, int Y) to)
        {
            if (figure.Progress < Figure.CellLength - 1) figure.Progress++;
            else
            {
                var side = (X: Math.Sign(to.X - figure.At.X), Y: Math.Sign(to.Y - figure.At.Y));
                if (side == (0, 0)) return false;
                figure.Direction = (byte)Array.IndexOf(Paths.Directions, side);
                figure.Progress  = 0;
            }
            Step(figure);
            return true;
        }

        /// <summary>A choice of the player: those who leave a building go all the way around its block instead of wandering.</summary>
        public bool ForcesWalkers { get; set; }

        /// <summary>Someone leaves the building to serve the streets, in the way that the player chose.</summary>
        public void StartRound(Figure figure, Building building, int length)
        {
            if (ForcesWalkers) StartCircuit(figure, building);
            else StartRoaming(figure, building, length);
        }

        /// <summary>
        /// Where a walker of this building heads first: the road closest to a point some cells away, on a side that
        /// changes every time. From there on it wanders.
        /// </summary>
        public void StartRoaming(Figure figure, Building building, int length)
        {
            figure.Building   = building.Id;
            figure.RoamLength = 0;
            figure.LongestRoam = length;
            figure.TurnSide   = 2;

            var side = Paths.Directions[building.RoamDirection & 6];
            building.RoamDirection = (building.RoamDirection + 2) & 6;
            var toward = _map.ClosestInside(building.X + side.X * RoamReach, building.Y + side.Y * RoamReach);
            bool found = Paths.ClosestRoad(_map, toward.X, toward.Y, 1, RoadSearch) is { } road && Head(figure, road, onRoads: true);
            figure.IsWandering     = !found;
            figure.StepsBeforeTurn = found ? (sbyte)-1 : (sbyte)100;
        }

        /// <summary>
        /// The other way to serve the streets, which the original does not have: all the way around the block of the
        /// building, always turning to its side, instead of wandering. Each time it leaves in another direction. A roadblock on
        /// the way around the block does not stop it, but it does not enter the streets that a roadblock closes.
        /// </summary>
        public void StartCircuit(Figure figure, Building building)
        {
            var at     = figure.At;
            var middle = (X: 2 * (building.X - at.X) + building.Size - 1, Y: 2 * (building.Y - at.Y) + building.Size - 1); // in halves of a cell
            // How much the building is to the right of who leaves in that direction. It is the most along its wall.
            int ToTheRight(int way) => Paths.Directions[way].X * middle.Y - Paths.Directions[way].Y * middle.X;
            int SideOf(int way) => ToTheRight(way) < 0 ? -2 : 2;
            var ways = Enumerable.Range(0, 4).Select(i => (building.RoamDirection + 2 * i) & 6)
                .Where(way => IsRoad(at.X + Paths.Directions[way].X, at.Y + Paths.Directions[way].Y, passesRoadblocks: true)
                    && !IsClosed(Beside(at, way), at, way, SideOf(way)))
                .OrderBy(way => Math.Abs(ToTheRight(way)) <= building.Size).ToArray();

            int direction          = ways.FirstOrDefault(building.RoamDirection & 6);
            building.RoamDirection = (direction + 2) & 6;
            figure.Building        = building.Id;
            figure.Direction       = (byte)direction;
            figure.TurnSide        = (sbyte)SideOf(direction);
            figure.StepsBeforeTurn = (sbyte)direction; // a circuit has no other use for it
            figure.RoamLength      = figure.CellsRoamed = 0;
            figure.LongestRoam     = LongestCircuit;
            figure.IsWandering     = true;
        }

        /// <summary>Whoever left on a circuit finishes it, even in another game.</summary>
        private static bool IsOnCircuit(Figure figure) => figure.LongestRoam == LongestCircuit;

        /// <summary>
        /// Only when it would leave again the way it first did: whoever comes back from a dead end passes the door and
        /// still has the other side to serve.
        /// </summary>
        private bool IsBackFromCircuit(Figure figure) =>
            IsOnCircuit(figure) && IsAtCrossing(figure) && figure.CellsRoamed > 0 && figure.At == figure.Source && WayOnCircuit(figure) == figure.StepsBeforeTurn;

        private int? WayOnCircuit(Figure figure) =>
            WayAround(figure.At, figure.Direction, figure.TurnSide, block => IsClosed(block, figure.Source, figure.StepsBeforeTurn, figure.TurnSide));

        /// <summary>To the side of the building if it can, or else ahead, to the other side, or back.</summary>
        private int? WayAround((int X, int Y) at, int direction, int turnSide, Func<(int X, int Y), bool> isClosed)
        {
            foreach (int turn in (ReadOnlySpan<int>)[turnSide, 0, -turnSide, 4])
            {
                int way  = (direction + turn) & 6;
                var next = Beside(at, way);
                if (IsRoad(next.X, next.Y, passesRoadblocks: true) && !(_map.IsRoadblock(next.X, next.Y) && isClosed(next))) return way;
            }
            return null;
        }

        private static (int X, int Y) Beside((int X, int Y) at, int way) => (at.X + Paths.Directions[way].X, at.Y + Paths.Directions[way].Y);

        /// <summary>
        /// Whether a roadblock stops who left on this circuit. Those where the way goes in and has to come back out by the same
        /// side close a street, and the others are part of the way around the block. All of them do when that way is too long
        /// for anyone to finish.
        /// </summary>
        private bool IsClosed((int X, int Y) block, (int X, int Y) from, int direction, int turnSide)
        {
            if (!_map.IsRoadblock(block.X, block.Y)) return false;
            var closed = new HashSet<(int X, int Y)>();
            while (!closed.Contains(block))
            {
                if (Lap(from, direction, turnSide, closed) is not { } lap) return true;
                var steps   = lap.ToHashSet();
                int already = closed.Count;
                foreach (var way in lap.Where(step => _map.IsRoadblock(step.To.X, step.To.Y)).GroupBy(step => step.To))
                    if (steps.Contains((way.Key, way.First().From))) closed.Add(way.Key);
                if (closed.Count == already) return lap.Count > LongestCircuit / Figure.CellLength;
            }
            return true;
        }

        /// <summary>From each cell to the next, until it would leave again the way it first did. Null if it never does, because the roads changed.</summary>
        private List<((int X, int Y) From, (int X, int Y) To)>? Lap((int X, int Y) from, int direction, int turnSide, HashSet<(int X, int Y)> closed)
        {
            var lap  = new List<((int X, int Y) From, (int X, int Y) To)>();
            var seen = new HashSet<((int X, int Y), int)>();
            var (at, way) = (from, direction);
            while (seen.Add((at, way)))
            {
                var next = Beside(at, way);
                lap.Add((at, next));
                if (WayAround(next, way, turnSide, closed.Contains) is not { } onward) return null;
                (at, way) = (next, onward);
                if (at == from && way == direction) return lap;
            }
            return null;
        }

        private byte? FollowCircuit(Figure figure)
        {
            if (WayOnCircuit(figure) is not { } way) return null;
            figure.CellsRoamed = (byte)Math.Min(byte.MaxValue, figure.CellsRoamed + 1);
            return (byte)way;
        }

        /// <summary>
        /// Advances a wanderer. False when it has walked enough, or when it has nowhere to go. As in the original, at a
        /// crossing the way depends on the random number of the cell and on how many cells it has walked.
        /// </summary>
        public bool Roam(Figure figure)
        {
            if (++figure.RoamLength >= figure.LongestRoam) return false;
            if (!figure.IsWandering)
            {
                if (!MeetsRoadblock(figure) && Walk(figure)) return true;
                _city.ClearRoute(figure);
                figure.IsWandering     = true;
                figure.RoamLength      = 0;
                figure.StepsBeforeTurn = 100;
            }

            if (figure.Progress < Figure.CellLength - 1) figure.Progress++;
            else if ((IsOnCircuit(figure) ? FollowCircuit(figure) : ChooseWay(figure)) is { } direction) Turn(figure, direction);
            else return false;
            Step(figure);
            return true;
        }

        /// <summary>
        /// Wanders and then comes back by the shortest way, not to where it left from but to the first road around the
        /// building. That is what sends walkers all the way around a loop. False once back. The action after roaming is
        /// always returning.
        /// </summary>
        public bool Patrol(Figure figure, Building building, FigureAction roaming)
        {
            if (figure.Action != roaming) return Walk(figure);
            if (IsBackFromCircuit(figure)) return false;
            if (Roam(figure)) return true;
            figure.Action = roaming + 1;
            return Paths.ClosestRoad(_map, building.X, building.Y, building.Size, DoorReach) is { } door && Head(figure, door, onRoads: true);
        }

        /// <summary>The figure is in the middle of a cell, about to choose where to go.</summary>
        public static bool IsAtCrossing(Figure figure) => figure.Progress >= Figure.CellLength - 1;

        private byte? ChooseWay(Figure figure)
        {
            var (x, y) = figure.At;
            var roads  = Paths.Directions.Select(side => IsRoad(x + side.X, y + side.Y, passesRoadblocks: figure.Type == Health.Plagued)).ToArray();
            int around = roads.Count(road => road);
            for (int corner = 1; corner < roads.Length; corner += 2) roads[corner] = false;
            int sides  = roads.Count(road => road);
            int back   = (figure.Direction + 4) & 7;
            bool vertical = back is 0 or 4;

            // On wide roads, goes straight instead of zigzagging.
            if (sides == 3 && around >= 5)
            {
                sides = 2;
                int along = vertical ? 0 : 2;
                int drop  = roads[along] && roads[along + 4] ? 2 - along : along;
                roads[drop] = roads[drop + 4] = false;
            }
            else if (sides == 4 && around >= 8)
            {
                sides = 2;
                int drop = vertical ? 2 : 0;
                roads[drop] = roads[drop + 4] = false;
            }

            figure.CellsRoamed++;
            int way = figure.Direction & 6;
            if (sides == 0) return null;
            if (sides == 1) return (byte)Array.IndexOf(roads, true);
            if (sides == 2)
            {
                if (roads[way] && figure.Direction == way) return (byte)way;
                figure.StepsBeforeTurn = -1;
                int turn = Enumerable.Range(0, 4).Select(side => side * 2).FirstOrDefault(side => roads[side] && side != back, -1);
                return turn < 0 ? null : (byte)turn;
            }

            way = (figure.CellsRoamed + _map.RandomAt(x, y)) & 6;
            if (roads[way] && way != back) return (byte)way;
            if (--figure.StepsBeforeTurn <= 0)
            {
                figure.StepsBeforeTurn = 5;
                figure.TurnSide        = (sbyte)-figure.TurnSide;
            }
            for (int i = 0; i < 4 && (!roads[way] || way == back); i++) way = (way + figure.TurnSide) & 6;
            return (byte)way;
        }

        private bool IsRoad(int x, int y, bool passesRoadblocks) => _map.Contains(x, y) && (_map.TerrainAt(x, y) & Terrain.Road) != 0 && (passesRoadblocks || !_map.IsRoadblock(x, y));

        private bool MeetsRoadblock(Figure figure)
        {
            if (!IsAtCrossing(figure) || figure.Route == 0 || figure.RouteStep >= figure.RouteLength) return false;
            var side = Paths.Directions[_city.RouteDirection(figure) % Paths.Directions.Length];
            return _map.IsRoadblock(figure.At.X + side.X, figure.At.Y + side.Y);
        }

        private static void Turn(Figure figure, byte direction)
        {
            figure.Direction = direction;
            figure.RouteStep++;
            figure.Progress = 0;
        }

        private void Step(Figure figure)
        {
            var side = Paths.Directions[figure.Direction % Paths.Directions.Length];
            figure.Fine = (figure.Fine.X + side.X, figure.Fine.Y + side.Y);
            figure.Rise();
            // Counts as being in the next cell from halfway there.
            if (figure.Progress != (Figure.CellLength + 1) / 2) return;
            figure.Previous = figure.At;
            _city.MoveFigure(figure, (figure.At.X + side.X, figure.At.Y + side.Y));
            if (_map.BridgeAt(figure.At.X, figure.At.Y) is > 0 and var piece) figure.Climb(Bridges.HeightOf(piece));
        }

        /// <summary>Sets a straight line to the corner of a cell, whatever is in between.</summary>
        public static void Aim(Figure figure, (int X, int Y) to)
        {
            figure.Progress    = Figure.CellLength;
            figure.Destination = to;
            figure.FineTarget  = (to.X * Figure.CellLength, to.Y * Figure.CellLength);
            figure.FineLeft    = LeftOf(figure);
            figure.FineError   = 0;
            figure.Direction   = Toward(figure.FineTarget.X - figure.Fine.X, figure.FineTarget.Y - figure.Fine.Y, figure.Direction);
        }

        /// <summary>Walks in a straight line to the cell, ignoring the terrain. False on arrival.</summary>
        public bool Approach(Figure figure)
        {
            var (left, at) = (figure.FineLeft, figure.Fine);
            if (left is { X: <= 0, Y: <= 0 }) return false;

            var side  = (X: Math.Sign(figure.FineTarget.X - at.X), Y: Math.Sign(figure.FineTarget.Y - at.Y));
            int most  = Math.Max(left.X, left.Y);
            bool alongX = left.X >= left.Y;
            figure.FineError += alongX ? left.Y : left.X;
            bool both = figure.FineError >= most;
            if (both) figure.FineError -= most;
            if (!alongX && !both) side.X = 0;
            if (alongX && !both) side.Y = 0;

            figure.Fine     = (at.X + side.X, at.Y + side.Y);
            figure.FineLeft = LeftOf(figure);
            var cell = (figure.Fine.X / Figure.CellLength, figure.Fine.Y / Figure.CellLength);
            if (cell == figure.At) return true;
            figure.Previous = figure.At;
            _city.MoveFigure(figure, cell);
            return true;
        }

        private static (int X, int Y) LeftOf(Figure figure) =>
            (Math.Abs(figure.FineTarget.X - figure.Fine.X), Math.Abs(figure.FineTarget.Y - figure.Fine.Y));

        /// <summary>The direction closest to the line. A figure at rest keeps the current one.</summary>
        private static byte Toward(int x, int y, byte current)
        {
            var side = (Math.Abs(y) > 2 * Math.Abs(x) ? 0 : Math.Sign(x), Math.Abs(x) > 2 * Math.Abs(y) ? 0 : Math.Sign(y));
            int direction = Array.IndexOf(Paths.Directions, side);
            return direction < 0 ? current : (byte)direction;
        }
    }
}
