using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// People arriving to occupy the plots or leaving a city they dislike, and the plots and houses themselves. Some rules were measured in saved
    /// games of the original.
    /// </summary>
    internal class Immigration(CityScene scene, Walking walking, HouseGrowth growth)
    {
        // Of a plot without a road, and of one that nobody can get to by the road it has.
        private const int DaysToVanish = 5, DaysOutOfReach = 9;

        // How many people come in a day to a city they like, or leave the worst one, and in which groups.
        private const int MostPerDay = 12, SmallestGroup = 4, LargestGroup = 4, SpaciousRoom = 8;
        private const int DaysBetween = 2, SmallestToLeave = 100, SafeLevel = 10;
        private const int StepsToPack = 5, ReachOfRoad = 5, LeavingImage = 747;
        private const int DepartureDelay = 10;
        private const int WalkerImage = 1568;
        // Those without a house: how long until they look for one, and between the times they look on their way out.
        private const int HomelessImage = 1464, StepsToLook = 51, StepsBetweenLooks = 30, LargestFamily = byte.MaxValue;
        private const FigureAction Leaving = (FigureAction)11;

        private readonly SavedCity _city = scene.City;
        private readonly CityMap _map = scene.Map;

        /// <summary>The line of a warning about people who come or leave.</summary>
        public event Action<int>? Warned;

        public void UpdateHouses()
        {
            var distances = Paths.DistancesFrom(_map, _city.Scenario.Entry, by: Crossing.OwnBoat);
            foreach (var house in _city.Buildings().Where(b => b.IsHouse).ToArray())
            {
                bool hasRoad = FindRoad(house, distances);
                int tooMany = house.Population - Capacity(house);
                if (tooMany > 0) Evict(house, tooMany);
                if (house.DaysWithoutRoad < (hasRoad ? DaysOutOfReach : DaysToVanish) || hasRoad && house.Population > 0) continue;
                Evict(house, house.Population);
                Vanish(house);
            }
            var houses = _city.Buildings().Where(b => b.IsHouse && b.EntryDistance > 0).ToArray();
            _city.People.SetHousing(houses.Sum(house => house.Population + house.Room), houses.Sum(house => house.Room));
            Migrate(houses);
        }

        public void MergeHouses()
        {
            foreach (var house in _city.Buildings().Where(b => b.IsHouse).ToArray())
                if (house.InUse && house.Population > 0) growth.Merge(house); // a neighbor may have just merged it into itself
        }

        /// <summary>False if there is no road beside the house, even one that leads nowhere.</summary>
        private bool FindRoad(Building house, int[,] distances)
        {
            var near     = Paths.RoadNear(_map, house.X, house.Y, house.Size);
            int distance = near is { } road ? distances[road.X, road.Y] : 0;
            house.EntryDistance   = distance;
            house.DaysWithoutRoad = distance > 0 ? 0 : Math.Min(house.DaysWithoutRoad + 1, DaysOutOfReach);
            house.Room            = distance > 0 && house.MonthsShut <= 0 ? Math.Max(0, Capacity(house) - house.Population) : 0;
            return near != null;
        }

        private int Capacity(Building house) => scene.Models.CapacityOf(house);

        private void Vanish(Building lot)
        {
            var cells = lot.Cells();
            scene.Remove(lot);
            foreach (var at in cells)
                scene.SetCell(at, new CityCell(_map.NumberOf(Ground.For(_map, at)), CityMap.SingleCell,
                    _map.TerrainAt(at.X, at.Y) & ~Terrain.Building));
        }

        /// <summary>How many come and leave today, by how people feel. Nobody comes just after others left, nor the other way around.</summary>
        private void Migrate(Building[] houses)
        {
            int before = _city.People[PeopleFact.Flow], flow = FlowFor(_city.People.Mood);
            if (flow > 0 && Simulation.Population.IsAtWar(_city))
            {
                (_city.People[PeopleFact.Flow], _city.People[PeopleFact.Refused]) = (0, 0);
                return;
            }
            _city.People[PeopleFact.Flow] = flow;
            // Arrivals and departures wait for some days after one another.
            var (wait, next) = flow > 0 ? (PeopleFact.DaysToCome, PeopleFact.DaysToLeave) : (PeopleFact.DaysToLeave, PeopleFact.DaysToCome);
            int people = 0;
            if (flow == 0 && flow != before) TellWhy(flow);
            if (flow != 0)
            {
                if (_city.People[wait] > 0) _city.People[wait]--;
                else if (flow > 0 || _city.Population > SmallestToLeave)
                {
                    people             = MostPerDay * Math.Abs(flow) / 100;
                    _city.People[next] = DaysBetween;
                    if (flow != before) TellWhy(flow);
                }
            }

            _city.People[PeopleFact.Refused] = 0;
            if (people == 0) return;
            var few = flow > 0 ? PeopleFact.FewComing : PeopleFact.FewLeaving;
            if (people < SmallestGroup) people += _city.People[few];
            _city.People[few] = people < SmallestGroup ? people : 0;
            if (people < SmallestGroup) return;
            if (flow > 0) SendImmigrants(houses, people);
            else SendAway(houses, people);
        }

        private static int FlowFor(int mood) => mood switch { > 70 => 100, > 60 => 75, >= 50 => 50, > 40 => 0, > 30 => -10, > 20 => -25, _ => -50 };

        /// <summary>Tells that people started to come or to leave, or what keeps them from it.</summary>
        private void TellWhy(int flow)
        {
            if (WhyNot(_city, flow) is { } line) Warned?.Invoke(line);
        }

        /// <summary>
        /// The line of the section of warnings about those who come or leave, if there is something to say. Whoever only asks for
        /// problems does not hear that people are coming, nor about the lack of houses.
        /// </summary>
        internal static int? WhyNot(SavedCity city, int flow, bool onlyProblems = false)
        {
            const int coming = 120, noHousing = 121, leaving = 128, enemies = 214, slowFlow = 80, manyArrivals = 5, fewPeople = 20;
            // From the wages on, the lines that say why people do not come, and then those that say why they leave.
            const int whyNotCome = 122, whyLeave = 129;
            int reason = (Complaint)city.People[PeopleFact.Complaint] switch
            {
                Complaint.Wages => 0, Complaint.Jobs => 1, Complaint.Food => 2, Complaint.Taxes => 3, Complaint.Slums => 4, _ => 5,
            };
            if (city.Population < fewPeople || city.File.Mission is 0 or 1 && reason is not (2 or 4)) return null;
            bool hasRoom = city.People[PeopleFact.Refused] == 0 && city.People.Room > 0;
            int line = flow < 0 ? hasRoom ? whyLeave + reason : leaving
                : Simulation.Population.IsAtWar(city) ? enemies
                : city.People.ArrivalsThisMonth >= manyArrivals ? coming
                : !hasRoom ? noHousing
                : flow >= slowFlow ? coming : whyNotCome + reason;
            return onlyProblems && line is coming or noHousing or leaving ? null : line;
        }

        private bool IsComing(Building house) =>
            _city.Figure(house.Immigrant) is { InUse: true, Type: Figure.Immigrant or Figure.Homeless } figure && figure.Home == house.Id;

        private void SendImmigrants(Building[] houses, int people)
        {
            // Those who died on the way leave their place to others.
            foreach (var each in houses.Where(house => house.Immigrant != 0 && !IsComing(house)))
            {
                var house = each;
                house.Immigrant = 0;
            }

            int left = people;
            foreach (var house in houses.Where(house => house.Room >= SpaciousRoom)) Send(house, LargestGroup);
            foreach (var house in houses) Send(house, house.Room);
            if (left == people) _city.People[PeopleFact.Refused] = people; // there was no place for anyone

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
                _city.People.ArrivalsThisMonth += group;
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
                _city.People.Remove(group, scene.Random);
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
                    if ((x, y) != (house.X, house.Y)) growth.Create(x, y);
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
            _city.FigureStore.Delete(figure);
        }

        /// <summary>People lose their house, and go to look for another one.</summary>
        public void Evict(Building house, int people)
        {
            if (people <= 0) return;
            house.Population -= people;
            _city.People.Remove(people, scene.Random);
            for (int left = people; left > 0; left -= LargestFamily)
            {
                if (walking.Appear(Figure.Homeless, (house.X, house.Y), FigureAction.Waiting) is not { } figure) return;
                figure.Image    = HomelessImage;
                figure.IsHidden = true;
                figure.People   = (byte)Math.Min(left, LargestFamily);
            }
        }

        /// <summary>
        /// Goes to the closest house with room or, if there is none, out of the city, still looking for one on the way.
        /// </summary>
        public void MoveHomeless(Figure figure)
        {
            var home = _city.Building(figure.Home);
            bool isExpected = figure.Home != 0 && home.IsHouse && home.Immigrant == figure.Id;
            switch (figure.Action)
            {
                case FigureAction.Waiting:
                    if (++figure.Wait <= StepsToLook) return;
                    figure.Wait = 0;
                    if (Settle(figure)) return;
                    if (!walking.Head(figure, _city.Scenario.Exit)) break;
                    figure.IsHidden = false;
                    figure.Action   = Leaving;
                    return;
                case FigureAction.Arriving when isExpected:
                    if (!walking.Walk(figure))
                    {
                        _city.FigureStore.ClearRoute(figure);
                        figure.OffRoute = true;
                        figure.Action   = FigureAction.Entering;
                        Walking.Aim(figure, (home.X, home.Y));
                    }
                    Show(figure, HomelessImage);
                    return;
                case FigureAction.Entering when isExpected:
                    if (walking.Approach(figure)) Show(figure, HomelessImage);
                    else Enter(figure, home);
                    return;
                case Leaving:
                    if (++figure.Wait > StepsBetweenLooks && Walking.IsAtCrossing(figure))
                    {
                        figure.Wait = 0;
                        if (Settle(figure)) return;
                    }
                    if (!walking.Walk(figure)) break;
                    Show(figure, HomelessImage);
                    return;
            }
            _city.FigureStore.Delete(figure);
        }

        /// <summary>Heads to the closest house with room that nobody else is going to. False if there is none within reach.</summary>
        private bool Settle(Figure figure)
        {
            var (x, y) = figure.At;
            var free = _city.Buildings().Where(house => house is { IsHouse: true, EntryDistance: > 0, Room: > 0 } && !IsComing(house)).ToArray();
            if (free.Length == 0) return false;
            var home = free.MinBy(house => Math.Max(Math.Abs(house.X - x), Math.Abs(house.Y - y)));
            if (Paths.RoadNear(_map, home.X, home.Y, home.Size) is not { } road) return false;
            _city.FigureStore.ClearRoute(figure);
            if (!walking.Head(figure, road)) return false;
            home.Immigrant  = figure.Id;
            figure.Home     = home.Id;
            figure.IsHidden = false;
            figure.Action   = FigureAction.Arriving;
            return true;
        }

        public void Move(Figure figure)
        {
            var home = _city.Building(figure.Home);
            if (!home.IsHouse || home.Immigrant != figure.Id)
            {
                _city.FigureStore.Delete(figure);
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
                        _city.FigureStore.Delete(figure);
                        return;
                    }
                    figure.IsHidden = false;
                    figure.Action   = FigureAction.Arriving;
                    return;
                case FigureAction.Arriving:
                    if (walking.Walk(figure)) break;
                    _city.FigureStore.ClearRoute(figure);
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
                _city.People.Add(people, scene.Random);
                scene.ShowHouse(home);
            }
            _city.FigureStore.Delete(figure);
        }
    }
}
