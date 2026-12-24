using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// People arriving to occupy the plots, and the plots and houses themselves. Paces and rules measured in saved
    /// games of the original.
    /// </summary>
    internal class Immigration(CityScene scene, Walking walking)
    {
        private const int DaysToVanish = 5;
        private const int PeoplePerCell = 5;

        // How many people set out per day, and the largest group that goes to a roomy house.
        private const int SmallestBatch = 5, BatchShare = 4, LargestGroup = 4, SpaciousRoom = 8;
        private const int DepartureDelay = 10;
        private const int WalkerImage = 1568;

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        public void CreateLot(int x, int y)
        {
            if (_city.NewBuilding() is not { } lot) return;
            lot.Create(Building.FirstHouse, x, y, 1, _map);
            lot.HouseSize = 1;
            _city.SetBuildingAt(x, y, lot.Id);
        }

        public void UpdateHouses()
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

        public void MergeHouses()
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
            scene.Remove(lot);
            scene.SetCell(at, new CityCell(_map.NumberOf(Ground.For(_map, at)), CityMap.SingleCell,
                _map.TerrainAt(at.X, at.Y) & ~Terrain.Building));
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
                scene.Remove(other);
            }
            house.Size     = house.HouseSize = 2;
            house.IsMerged = true;
            house.Room     = Math.Max(0, Capacity(house) - house.Population);
            house.HighestPopulation = Math.Max(house.HighestPopulation, house.Population);
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++) _city.SetBuildingAt(house.X + x, house.Y + y, house.Id);
            ShowHouse(house);
        }

        private void ShowHouse(Building house) =>
            scene.Show(house, HouseImages.For(house.Type - Building.FirstHouse, house.Size, _map.RandomAt(house.X, house.Y)));

        private void SendImmigrants(Building[] houses)
        {
            int left = Math.Max(SmallestBatch, houses.Sum(house => house.Room) / BatchShare);
            foreach (var house in houses.Where(house => house.Room >= SpaciousRoom)) Send(house, LargestGroup);
            foreach (var house in houses) Send(house, house.Room);

            void Send(Building house, int most)
            {
                int people = Math.Min(left, most);
                if (people <= 0 || house.Immigrant != 0
                    || walking.Appear(Figure.Immigrant, _city.Scenario.Entry, FigureAction.Waiting) is not { } figure) return;
                left -= people;
                figure.Image    = WalkerImage;
                figure.Wait     = DepartureDelay + house.Delay;
                figure.IsHidden = true;
                figure.People   = (byte)people;
                figure.Home     = house.Id;
                house.Immigrant = figure.Id;
                _city.ArrivalsThisMonth += people;
            }
        }

        public void Move(Figure figure)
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
                    if (Paths.RoadNear(_map, home.X, home.Y, home.Size) is not { } road || !walking.Head(figure, road))
                    {
                        home.Immigrant = 0;
                        _city.DeleteFigure(figure);
                        return;
                    }
                    figure.IsHidden = false;
                    figure.Action   = FigureAction.Arriving;
                    return;
                case FigureAction.Arriving:
                    if (walking.Walk(figure)) break;
                    _city.ClearRoute(figure);
                    figure.OffRoute = true;
                    figure.Action   = FigureAction.Entering;
                    Walking.Aim(figure, (home.X, home.Y));
                    break;
                case FigureAction.Entering:
                    if (walking.Approach(figure)) break;
                    Enter(figure, home);
                    return;
                default: // a state we do not know yet, from a saved game of the original
                    return;
            }
            Walking.Animate(figure, WalkerImage);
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
                _city.AddPeople(people, scene.Random);
                ShowHouse(home);
            }
            _city.DeleteFigure(figure);
        }
    }
}
