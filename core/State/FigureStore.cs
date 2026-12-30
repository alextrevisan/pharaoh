using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>The records of the figures, who is in each cell and the paths that they follow. Number 0 belongs to none.</summary>
    internal sealed class FigureStore
    {
        internal const int Records = 21;
        private const int Grid = 12, RouteOwners = 22, Routes = 23, Sequence = 86;
        private const int Places = 2000, RouteCount = 1000, RouteSize = 500, LongestParty = 10;

        private readonly CityMap _map;
        private readonly BuildingStore _buildings;
        private readonly Commerce _commerce;
        private readonly byte[] _records, _grid, _routeOwners, _routes, _ferryLoads, _sequence;

        // As that of the buildings, it is not saved and belongs to this city. Only New puts a free place in use.
        private int _highest = Places - 1;

        public FigureStore(SaveFile file, CityMap map, BuildingStore buildings, Commerce commerce)
        {
            (_map, _buildings, _commerce) = (map, buildings, commerce);
            (_records, _grid, _routeOwners, _routes, _ferryLoads, _sequence) = (file[Records], file[Grid], file[RouteOwners], file[Routes], file[FerryLoad.Chunk], file[Sequence]);
            while (_highest > 0 && !this[_highest].InUse) _highest--;
        }

        public Figure this[int id] => new(_records, id);

        /// <summary>Those in use.</summary>
        public IEnumerable<Figure> All()
        {
            for (int id = 1; id <= _highest; id++) // it may grow meanwhile
                if (this[id] is { InUse: true } figure) yield return figure;
        }

        /// <summary>A free record already initialized, or null if there is no room for another.</summary>
        public Figure? New()
        {
            for (int id = 1; id < Places; id++)
            {
                var figure = this[id];
                if (figure.InUse) continue;
                figure.Create();
                _highest = Math.Max(_highest, id);
                figure.Sequence = _sequence.TakeNext();
                return figure;
            }
            return null;
        }

        /// <summary>
        /// Takes the figure to another cell. The map stores the first one of each cell, and each figure the next; the
        /// original hangs if this list is wrong.
        /// </summary>
        public void Move(Figure figure, (int X, int Y) to)
        {
            Lift(figure);
            figure.At   = to;
            figure.Cell = _map.GridCell(to.X, to.Y);
            var others = At(to.X, to.Y).ToArray();
            figure.PlaceInCell = others.Length;
            if (others.Length == 0) SetFirst(to, figure.Id);
            else
            {
                var last = others[^1];
                last.Next = figure.Id;
            }
        }

        public IEnumerable<Figure> At(int x, int y)
        {
            var seen = new HashSet<int>();
            int id   = _grid.UShort(_map.GridCell(x, y) * 2);
            while (id is > 0 and < Places && seen.Add(id))
            {
                var figure = this[id];
                yield return figure;
                id = figure.Next;
            }
        }

        /// <summary>Takes the figure off the map, to be put back with <see cref="Move"/>.</summary>
        public void Lift(Figure figure)
        {
            var at = figure.At;
            if (!_map.IsOnGrid(at.X, at.Y)) return; // an arrow may be out of the map
            var here = At(at.X, at.Y).ToArray();
            int place = Array.FindIndex(here, other => other.Id == figure.Id);
            if (place == 0) SetFirst(at, figure.Next);
            else if (place > 0) here[place - 1].Next = figure.Next;
            figure.Next = 0;
        }

        private void SetFirst((int X, int Y) at, int id) => _grid.SetUShort(_map.GridCell(at.X, at.Y) * 2, id);

        /// <summary>
        /// Makes the lists of who is in each cell again if they are wrong, and tells whether they were. Older versions left in them
        /// whoever went out of the map, such as an arrow, and the number was then given to someone else.
        /// </summary>
        public bool MendCells()
        {
            var listed   = new HashSet<int>();
            bool isRight = true;
            for (int cell = 0; cell < CityMap.GridCells && isRight; cell++)
                for (int id = _grid.UShort(cell * 2); id != 0 && isRight; id = this[id].Next)
                    isRight = id < Places && listed.Add(id) && this[id] is { InUse: true } figure && figure.Cell == cell;
            if (isRight) return false;

            Array.Clear(_grid);
            foreach (var each in All().ToArray())
            {
                var figure = each;
                figure.Next = 0;
                if (!IsAboard(figure) && _map.IsOnGrid(figure.At.X, figure.At.Y)) Move(figure, figure.At);
            }
            return true;
        }

        // On a boat, or behind someone who is. Nobody of these is on the map.
        private bool IsAboard(Figure figure)
        {
            var loads = Enumerable.Range(1, FerryLoad.Count - 1).Select(id => new FerryLoad(_ferryLoads, id)).Where(load => load.InUse).ToArray();
            for (int i = 0; i < LongestParty; i++)
            {
                if (figure.IsAboard || loads.Any(load => load.Has(figure.Id))) return true;
                if (figure.Follows is not (> 0 and < Places) || !this[figure.Follows].InUse) return false;
                figure = this[figure.Follows];
            }
            return false;
        }

        public void Delete(Figure figure)
        {
            if (figure.TradeCity != 0)
                foreach (var city in _commerce.Cities.Where(city => city.Number == figure.TradeCity)) city.Forget(figure.Id); // and it may send another
            if (HasTeam(figure.Type) && figure.Building > 0)
            {
                var house = _buildings[figure.Building];
                house.Team = Math.Max(0, house.Team - 1); // whatever happened to them, another may leave
            }
            Lift(figure);
            ClearRoute(figure);
            figure.Delete();
        }

        /// <summary>Those that a building sends out several at a time: hunters, and those who cut trees or reeds.</summary>
        private static bool HasTeam(int figure) => figure is FigureType.Hunter or FigureType.TreeCutter or FigureType.ReedCutter;

        /// <summary>The cities forget the traders that are no more. Older versions did not when they were killed.</summary>
        public void ForgetLostTraders()
        {
            foreach (var city in _commerce.Cities)
                for (int slot = 0; slot < TradeCity.Slots; slot++)
                    if (city.Trader(slot) is > 0 and < Places and var trader && (!this[trader].InUse || this[trader].TradeCity != city.Number)) city.SetTrader(slot, 0);
        }

        /// <summary>Counts who is out for each building. Older versions did not take away those who died.</summary>
        public void CountTeams()
        {
            var teams = All().Where(figure => HasTeam(figure.Type)).GroupBy(figure => figure.Building).ToDictionary(team => team.Key, team => team.Count());
            foreach (var each in _buildings.All().Where(b => b.Type is BuildingCatalog.HuntingLodge or BuildingCatalog.WoodCutter or BuildingCatalog.ReedGatherer))
            {
                var house = each;
                house.Team = teams.GetValueOrDefault(house.Id);
            }
        }

        /// <summary>Stores the person's path. False if it is too long or there is no room.</summary>
        public bool SetRoute(Figure figure, byte[] directions)
        {
            ClearRoute(figure);
            if (directions.Length > RouteSize) return false;
            for (int route = 1; route < RouteCount; route++)
            {
                if (RouteOwner(route) != 0) continue;
                SetRouteOwner(route, figure.Id);
                var steps = _routes.AsSpan(route * RouteSize, RouteSize);
                steps.Clear();
                directions.CopyTo(steps);
                (figure.Route, figure.RouteStep, figure.RouteLength) = (route, 0, directions.Length);
                return true;
            }
            return false;
        }

        public void ClearRoute(Figure figure)
        {
            if (figure.Route is > 0 and < RouteCount && RouteOwner(figure.Route) == figure.Id) SetRouteOwner(figure.Route, 0);
            figure.Route = 0;
        }

        /// <summary>Direction of the next step of the path.</summary>
        public byte RouteDirection(Figure figure) => RouteDirection(figure, figure.RouteStep);
        public byte RouteDirection(Figure figure, int step) => _routes[figure.Route * RouteSize + step];

        /// <summary>The original counts those who leave and come back, and this game looks at who is in the streets.</summary>
        public void CountPeopleOut()
        {
            var people = All().Where(f => f.Type is FigureType.Peasant or FigureType.Carpenter or FigureType.Bricklayer or FigureType.Stonemason or FigureType.Artisan)
                .GroupBy(f => f.Building).ToDictionary(group => group.Key, group => group.Count());
            foreach (var each in _buildings.All().Where(b => b.Type is BuildingCatalog.WorkCamp or BuildingCatalog.CarpentersGuild or BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild or BuildingCatalog.ArtisansGuild))
            {
                var building = each;
                building.PeopleOut = (byte)people.GetValueOrDefault(building.Id);
            }
        }

        private int RouteOwner(int route) => _routeOwners.UShort(route * 2);
        private void SetRouteOwner(int route, int figure) => _routeOwners.SetUShort(route * 2, figure);
    }
}
