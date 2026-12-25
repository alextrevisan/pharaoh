using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// People arriving to occupy the plots or leaving a city they dislike, and the plots and houses themselves. Some rules were measured in saved
    /// games of the original.
    /// </summary>
    internal class Immigration(CityScene scene, Walking walking)
    {
        private const int DaysToVanish = 5;

        // How many people come in a day to a city they like, or leave the worst one, and in which groups.
        private const int MostPerDay = 12, SmallestGroup = 4, LargestGroup = 4, SpaciousRoom = 8;
        private const int DaysBetween = 2, SmallestToLeave = 100, SafeLevel = 10;
        private const int StepsToPack = 5, ReachOfRoad = 5, LeavingImage = 747;
        private const int DepartureDelay = 10;
        private const int WalkerImage = 1568;

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        /// <summary>The line of a warning about people who come or leave.</summary>
        public event Action<int>? Warned;

        public void CreateLot(int x, int y)
        {
            if (_city.NewBuilding() is not { } lot) return;
            lot.Create(Building.FirstHouse, x, y, 1, _map);
            lot.HouseSize = 1;
            _city.SetBuildingAt(x, y, lot.Id);
        }

        public void UpdateHouses()
        {
            var distances = Paths.DistancesFrom(_map, _city.Scenario.Entry, by: Crossing.OwnBoat);
            foreach (var house in _city.Buildings().Where(b => b.IsHouse).ToArray())
            {
                FindRoad(house, distances);
                if (house is { Population: 0 } && house.DaysWithoutRoad >= DaysToVanish) Vanish(house);
            }
            var houses = _city.Buildings().Where(b => b.IsHouse && b.EntryDistance > 0).ToArray();
            _city.SetHousing(houses.Sum(house => house.Population + house.Room), houses.Sum(house => house.Room));
            Migrate(houses);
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
            house.Room            = distance > 0 && house.MonthsShut <= 0 ? Math.Max(0, Capacity(house) - house.Population) : 0;
        }

        private int Capacity(Building house) => scene.Models.CapacityOf(house);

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
            scene.ShowHouse(house);
        }

        /// <summary>How many come and leave today, by how people feel. Nobody comes just after others left, nor the other way around.</summary>
        private void Migrate(Building[] houses)
        {
            int before = _city[PeopleFact.Flow], flow = FlowFor(_city.Mood);
            _city[PeopleFact.Flow] = flow;
            // Arrivals and departures wait for some days after one another.
            var (wait, next) = flow > 0 ? (PeopleFact.DaysToCome, PeopleFact.DaysToLeave) : (PeopleFact.DaysToLeave, PeopleFact.DaysToCome);
            int people = 0;
            if (flow == 0 && flow != before) TellWhy(flow);
            if (flow != 0)
            {
                if (_city[wait] > 0) _city[wait]--;
                else if (flow > 0 || _city.Population > SmallestToLeave)
                {
                    people      = MostPerDay * Math.Abs(flow) / 100;
                    _city[next] = DaysBetween;
                    if (flow != before) TellWhy(flow);
                }
            }

            _city[PeopleFact.Refused] = 0;
            if (people == 0) return;
            var few = flow > 0 ? PeopleFact.FewComing : PeopleFact.FewLeaving;
            if (people < SmallestGroup) people += _city[few];
            _city[few] = people < SmallestGroup ? people : 0;
            if (people < SmallestGroup) return;
            if (flow > 0) SendImmigrants(houses, people);
            else SendAway(houses, people);
        }

        private static int FlowFor(int mood) => mood switch { > 70 => 100, > 60 => 75, >= 50 => 50, > 40 => 0, > 30 => -10, > 20 => -25, _ => -50 };

        /// <summary>Tells that people started to come or to leave, or what keeps them from it.</summary>
        private void TellWhy(int flow)
        {
            const int coming = 120, noHousing = 121, leaving = 128, slowFlow = 80, manyArrivals = 5, fewPeople = 20;
            // From the wages on, the lines that say why people do not come, and then those that say why they leave.
            const int whyNotCome = 122, whyLeave = 129;
            int reason = (Complaint)_city[PeopleFact.Complaint] switch
            {
                Complaint.Wages => 0, Complaint.Jobs => 1, Complaint.Food => 2, Complaint.Taxes => 3, Complaint.Slums => 4, _ => 5,
            };
            if (_city.Population < fewPeople || _city.File.Mission is 0 or 1 && reason is not (2 or 4)) return;
            bool hasRoom = _city[PeopleFact.Refused] == 0 && _city.Room > 0;
            Warned?.Invoke(flow < 0 ? hasRoom ? whyLeave + reason : leaving
                : _city.ArrivalsThisMonth >= manyArrivals ? coming
                : !hasRoom ? noHousing
                : flow >= slowFlow ? coming : whyNotCome + reason);
        }

        private void SendImmigrants(Building[] houses, int people)
        {
            // Those who died on the way leave their place to others.
            foreach (var each in houses.Where(house => house.Immigrant != 0 && !_city.Figure(house.Immigrant).InUse))
            {
                var house = each;
                house.Immigrant = 0;
            }

            int left = people;
            foreach (var house in houses.Where(house => house.Room >= SpaciousRoom)) Send(house, LargestGroup);
            foreach (var house in houses) Send(house, house.Room);
            if (left == people) _city[PeopleFact.Refused] = people; // there was no place for anyone

            void Send(Building house, int most)
            {
                int group = Math.Min(left, most);
                if (group <= 0 || house.Immigrant != 0
                    || walking.Appear(Figure.Immigrant, _city.Scenario.Entry, FigureAction.Waiting) is not { } figure) return;
                left -= group;
                figure.Image    = WalkerImage;
                figure.Wait     = DepartureDelay + house.Delay;
                figure.IsHidden = true;
                figure.People   = (byte)group;
                figure.Home     = house.Id;
                house.Immigrant = figure.Id;
                _city.ArrivalsThisMonth += group;
            }
        }

        /// <summary>People leave the city, first those of the poorest houses.</summary>
        private void SendAway(Building[] houses, int people)
        {
            foreach (var each in houses.Where(house => house.Population > 0 && house.Level < SafeLevel).OrderBy(house => house.Level).ToArray())
            {
                var house = each;
                int group = Math.Min(people, Math.Min(house.Population, LargestGroup));
                if (group == 0) return;
                people -= group;
                _city.RemovePeople(group, scene.Random);
                var at = (house.X, house.Y);
                house.Population -= group;
                house.Room       += group;
                if (house.Population == 0) Abandon(house);
                if (walking.Appear(Figure.Emigrant, at, FigureAction.Waiting) is not { } figure) continue;
                figure.Image    = LeavingImage;
                figure.IsHidden = true;
                figure.People   = (byte)group;
            }
        }

        /// <summary>A house without people is an empty plot again, or four if it was large.</summary>
        private void Abandon(Building house)
        {
            int size = house.Size;
            (house.Type, house.Level) = (Building.FirstHouse, 0);
            house.Size     = house.HouseSize = 1;
            house.IsMerged = false;
            house.Room     = Capacity(house);
            for (int y = house.Y; y < house.Y + size; y++)
                for (int x = house.X; x < house.X + size; x++)
                {
                    if ((x, y) != (house.X, house.Y)) CreateLot(x, y);
                    scene.SetCell((x, y), new CityCell(_map.NumberOf(Construction.Lot), CityMap.SingleCell, _map.TerrainAt(x, y)));
                }
        }

        /// <summary>Someone goes from the house to the closest road and from there out of the city.</summary>
        public void MoveAway(Figure figure)
        {
            switch (figure.Action)
            {
                case FigureAction.Waiting:
                    if (++figure.Wait < StepsToPack) return;
                    figure.Wait = 0;
                    if (Paths.ClosestRoad(_map, figure.At.X, figure.At.Y, 1, ReachOfRoad) is not { } road) break;
                    figure.Action   = FigureAction.Arriving;
                    figure.OffRoute = true;
                    Walking.Aim(figure, road);
                    return;
                case FigureAction.Arriving:
                    if (walking.Approach(figure))
                    {
                        figure.IsHidden = _city.BuildingAt(figure.At.X, figure.At.Y) != 0;
                        Show(figure, LeavingImage);
                        return;
                    }
                    figure.OffRoute = false;
                    if (!walking.Head(figure, _city.Scenario.Exit)) break;
                    figure.IsHidden = false;
                    figure.Action   = FigureAction.Entering;
                    return;
                case FigureAction.Entering when walking.Walk(figure):
                    Show(figure, LeavingImage);
                    return;
            }
            _city.DeleteFigure(figure);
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
            Show(figure, WalkerImage);
        }

        /// <summary>They have boats of their own to cross where there is a ferry.</summary>
        private void Show(Figure figure, int walkerImage)
        {
            Walking.Animate(figure, walkerImage);
            if (_map.IsFerryLane(figure.At.X, figure.At.Y)) Ferries.ShowSailing(figure);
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
                scene.ShowHouse(home);
            }
            _city.DeleteFigure(figure);
        }
    }
}
