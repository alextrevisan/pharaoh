using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A person or animal to draw. The position is in cells, and the image is an index in SprMain.</summary>
    public readonly record struct VisibleFigure(int Id, int Image, float X, float Y);

    /// <summary>
    /// What happens in the city as time passes: for now, people arriving to occupy the plots.
    /// Paces and rules measured in saved games of the original.
    /// </summary>
    public class CityLife
    {
        // Steps of the day. The house one is exact; the merging one is only known to be between 36 and 20 of the next day.
        private const int HouseStep = 23, MergeStep = 43;
        private const int DaysToVanish = 5;
        private const int PeoplePerCell = 5;

        // How many people set out per day, and the largest group that goes to a roomy house.
        private const int SmallestBatch = 5, BatchShare = 4, LargestGroup = 4, SpaciousRoom = 8;
        private const int DepartureDelay = 10;

        private const int FirstSprite = 683; // what separates the stored number from the index in SprMain
        private const int ImmigrantImage = 1568, WalkFrames = 12;

        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly HashSet<(int X, int Y)> _touched = new();
        private readonly Random _random;

        public CityLife(SavedCity city, int? seed = null)
        {
            _city   = city;
            _map    = city.Map;
            _random = seed is { } fixedSeed ? new Random(fixedSeed) : new Random();
        }

        /// <summary>Cells whose image or terrain changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;
        public event Action? PopulationChanged;

        /// <summary>Advances one step of the clock and everything that depends on it.</summary>
        public TimePassed Advance()
        {
            var passed = _city.AdvanceClock();
            if (passed is TimePassed.Month or TimePassed.Year) _city.ArrivalsThisMonth = 0;
            foreach (var figure in _city.Figures())
                if (figure.Type == Figure.Immigrant) MoveImmigrant(figure);
            if (_city.CurrentStep == HouseStep) UpdateHouses();
            if (_city.CurrentStep == MergeStep) MergeHouses();
            Announce();
            return passed;
        }

        public IEnumerable<VisibleFigure> VisibleFigures() =>
            from figure in _city.Figures()
            where !figure.IsHidden && figure.Image > FirstSprite
            select new VisibleFigure(figure.Id, figure.Image - FirstSprite,
                figure.Fine.X / (float)Figure.CellLength, figure.Fine.Y / (float)Figure.CellLength);

        /// <summary>Creates or deletes the buildings of the cells the player changed.</summary>
        public void OnBuilt(IReadOnlyCollection<(int X, int Y)> cells)
        {
            int before = _city.Population;
            foreach (var (x, y) in cells.OrderBy(at => at.Y).ThenBy(at => at.X))
            {
                bool built = (_map.TerrainAt(x, y) & Terrain.Building) != 0;
                int id     = _city.BuildingAt(x, y);
                if (id == 0 && built && _map.ImageAt(x, y) == Construction.Lot) CreateLot(x, y);
                else if (id != 0 && !built) Remove(_city.Building(id));
            }
            if (_city.Population != before) PopulationChanged?.Invoke();
        }

        private void CreateLot(int x, int y)
        {
            if (_city.NewBuilding() is not { } lot) return;
            (lot.X, lot.Y, lot.Cell) = (x, y, _map.GridCell(x, y));
            lot.Type  = Building.FirstHouse;
            lot.Size  = lot.HouseSize = 1;
            lot.Delay = (byte)(_map.RandomAt(x, y) & 0x7f);
            _city.SetBuildingAt(x, y, lot.Id);
        }

        /// <summary>Deletes the building and its link to the map. The terrain is up to the caller.</summary>
        private void Remove(Building building)
        {
            if (building.IsHouse) _city.RemovePeople(building.Population, _random);
            for (int y = building.Y; y < building.Y + building.Size; y++)
                for (int x = building.X; x < building.X + building.Size; x++)
                    if (_map.Contains(x, y) && _city.BuildingAt(x, y) == building.Id) _city.SetBuildingAt(x, y, 0);
            building.Delete();
        }

        private void UpdateHouses()
        {
            var distances = Paths.DistancesFrom(_map, _city.Scenario.Entry);
            foreach (var house in _city.Buildings().Where(b => b.IsHouse).ToArray())
            {
                FindRoad(house, distances);
                if (house is { Population: 0 } && house.DaysWithoutRoad >= DaysToVanish) Vanish(house);
            }
            var houses = _city.Buildings().Where(b => b.IsHouse && b.EntryDistance > 0).ToArray();
            _city.SetHousing(houses.Sum(house => house.Population + house.Room), houses.Sum(house => house.Room));
            SendImmigrants(houses);
        }

        private void MergeHouses()
        {
            foreach (var house in _city.Buildings().Where(b => b.IsHouse).ToArray())
                if (house.InUse && house.Population > 0) Merge(house); // a neighbor may have just merged it into itself
        }

        private void FindRoad(Building house, int[,] distances)
        {
            int distance = Paths.RoadNear(_map, house.X, house.Y, house.Size) is { } road ? distances[road.X, road.Y] : 0;
            house.EntryDistance   = distance;
            house.DaysWithoutRoad = distance > 0 ? 0 : Math.Min(house.DaysWithoutRoad + 1, DaysToVanish);
            house.Room            = distance > 0 ? Math.Max(0, Capacity(house) - house.Population) : 0;
        }

        private static int Capacity(Building house) => PeoplePerCell * house.Size * house.Size;

        private void Vanish(Building lot)
        {
            var at = (lot.X, lot.Y);
            Remove(lot);
            _map.SetCell(at.X, at.Y, new CityCell(_map.NumberOf(Ground.For(_map, at)), CityMap.SingleCell,
                _map.TerrainAt(at.X, at.Y) & ~Terrain.Building));
            _touched.Add(at);
        }

        /// <summary>Merges into a single 2x2 an inhabited house and three neighbors of the same level.</summary>
        private void Merge(Building house)
        {
            if (house.Size != 1 || (_map.RandomAt(house.X, house.Y) & 7) >= 5) return;

            var others = new[] { (1, 0), (0, 1), (1, 1) }
                .Select(side => (X: house.X + side.Item1, Y: house.Y + side.Item2))
                .Select(at => _map.Contains(at.X, at.Y) ? _city.BuildingAt(at.X, at.Y) : 0)
                .Where(id => id != 0).Select(_city.Building)
                .Where(other => other.IsHouse && other.Size == 1 && other.Type == house.Type).ToArray();
            if (others.Length != 3) return;

            foreach (var other in others)
            {
                house.Population += other.Population;
                other.Population  = 0; // nobody left
                Remove(other);
            }
            house.Size     = house.HouseSize = 2;
            house.IsMerged = true;
            house.Room     = Math.Max(0, Capacity(house) - house.Population);
            house.HighestPopulation = Math.Max(house.HighestPopulation, house.Population);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) _city.SetBuildingAt(house.X + x, house.Y + y, house.Id);
            ShowHouse(house);
        }

        private void ShowHouse(Building house)
        {
            var image = HouseImages.For(house.Type - Building.FirstHouse, house.Size, _map.RandomAt(house.X, house.Y));
            for (int y = 0; y < house.Size; y++)
                for (int x = 0; x < house.Size; x++)
                {
                    var at = (X: house.X + x, Y: house.Y + y);
                    _map.SetCell(at.X, at.Y, new CityCell(_map.NumberOf(image), CityMap.EdgeOf(x, y, house.Size),
                        _map.TerrainAt(at.X, at.Y)));
                    _touched.Add(at);
                }
        }

        private void SendImmigrants(Building[] houses)
        {
            int left = Math.Max(SmallestBatch, houses.Sum(house => house.Room) / BatchShare);
            foreach (var house in houses.Where(house => house.Room >= SpaciousRoom)) Send(house, LargestGroup);
            foreach (var house in houses) Send(house, house.Room);

            void Send(Building house, int most)
            {
                int people = Math.Min(left, most);
                if (people <= 0 || house.Immigrant != 0 || _city.NewFigure() is not { } figure) return;
                left -= people;

                var entry = _city.Scenario.Entry;
                figure.Type  = Figure.Immigrant;
                figure.Image = ImmigrantImage;
                figure.Previous = figure.Source = figure.Destination = entry;
                _city.MoveFigure(figure, entry);
                figure.Fine  = (entry.X * Figure.CellLength, entry.Y * Figure.CellLength);
                figure.Action   = FigureAction.Waiting;
                figure.Wait     = DepartureDelay + house.Delay;
                figure.Progress = Figure.CellLength;
                figure.IsHidden = true;
                figure.People   = (byte)people;
                figure.Home     = house.Id;
                house.Immigrant = figure.Id;
                _city.ArrivalsThisMonth += people;
            }
        }

        private void MoveImmigrant(Figure figure)
        {
            var home = _city.Building(figure.Home);
            if (!home.IsHouse || home.Immigrant != figure.Id)
            {
                _city.DeleteFigure(figure);
                return;
            }

            switch (figure.Action)
            {
                case FigureAction.Waiting:
                    if (--figure.Wait > 0) return;
                    figure.Wait = 0;
                    if (Paths.RoadNear(_map, home.X, home.Y, home.Size) is not { } road
                        || Paths.Find(_map, figure.At, road) is not { } path || !_city.SetRoute(figure, path))
                    {
                        home.Immigrant = 0;
                        _city.DeleteFigure(figure);
                        return;
                    }
                    figure.Destination = road;
                    figure.IsHidden    = false;
                    figure.Action      = FigureAction.Arriving;
                    return;
                case FigureAction.Arriving:
                    if (Walk(figure)) break;
                    _city.ClearRoute(figure);
                    figure.OffRoute    = true;
                    figure.Action      = FigureAction.Entering;
                    figure.Progress    = Figure.CellLength;
                    figure.Destination = (home.X, home.Y);
                    figure.FineTarget  = (home.X * Figure.CellLength, home.Y * Figure.CellLength);
                    figure.FineLeft    = (Math.Abs(figure.FineTarget.X - figure.Fine.X), Math.Abs(figure.FineTarget.Y - figure.Fine.Y));
                    figure.FineError   = 0;
                    figure.Direction   = Toward(figure.FineTarget.X - figure.Fine.X, figure.FineTarget.Y - figure.Fine.Y, figure.Direction);
                    break;
                case FigureAction.Entering:
                    if (Approach(figure)) break;
                    Enter(figure, home);
                    return;
                default: // a state we do not know yet, from a saved game of the original
                    return;
            }
            figure.Frame = (byte)((figure.Frame + 1) % WalkFrames);
            figure.Image = ImmigrantImage + figure.Direction + Paths.Directions.Length * figure.Frame;
        }

        /// <summary>Walks along the traced path. False when it ends.</summary>
        private bool Walk(Figure figure)
        {
            if (figure.Progress >= Figure.CellLength - 1)
            {
                if (figure.RouteStep >= figure.RouteLength) return false;
                figure.Direction = _city.RouteDirection(figure);
                figure.RouteStep++;
                figure.Progress = 0;
            }
            else figure.Progress++;

            var side = Paths.Directions[figure.Direction % Paths.Directions.Length];
            figure.Fine = (figure.Fine.X + side.X, figure.Fine.Y + side.Y);
            // Counts as being in the next cell from halfway there.
            if (figure.Progress == (Figure.CellLength + 1) / 2)
            {
                figure.Previous = figure.At;
                _city.MoveFigure(figure, (figure.At.X + side.X, figure.At.Y + side.Y));
            }
            return true;
        }

        /// <summary>Walks in a straight line to the cell, ignoring the terrain. False on arrival.</summary>
        private bool Approach(Figure figure)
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
            figure.FineLeft = (Math.Abs(figure.FineTarget.X - figure.Fine.X), Math.Abs(figure.FineTarget.Y - figure.Fine.Y));
            var cell = (figure.Fine.X / Figure.CellLength, figure.Fine.Y / Figure.CellLength);
            if (cell != figure.At) _city.MoveFigure(figure, cell);
            return true;
        }

        /// <summary>The direction closest to the line. A figure at rest keeps the current one.</summary>
        private static byte Toward(int x, int y, byte current)
        {
            var side = (Math.Abs(y) > 2 * Math.Abs(x) ? 0 : Math.Sign(x), Math.Abs(x) > 2 * Math.Abs(y) ? 0 : Math.Sign(y));
            int direction = Array.IndexOf(Paths.Directions, side);
            return direction < 0 ? current : (byte)direction;
        }

        private void Enter(Figure figure, Building home)
        {
            int people = Math.Min(figure.People, Capacity(home) - home.Population);
            home.Immigrant = 0;
            if (people > 0)
            {
                home.Population += people;
                home.HighestPopulation = Math.Max(home.HighestPopulation, home.Population);
                home.Room = Capacity(home) - home.Population;
                _city.AddPeople(people, _random);
                ShowHouse(home);
                PopulationChanged?.Invoke();
            }
            _city.DeleteFigure(figure);
        }

        private void Announce()
        {
            if (_touched.Count == 0) return;
            var cells = _touched.ToArray();
            _touched.Clear();
            Changed?.Invoke(cells);
        }
    }
}
