using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// How healthy the city is, from 0 to 100, and what kills its people. Disease comes to the houses without a
    /// physician and malaria to those near water and marshes, which passes it on to the houses around. The plague comes
    /// to cities in poor health, and one of the sick walks the streets with it.
    /// </summary>
    internal class Health(CityScene scene, Walking walking)
    {
        public const int Plagued = FigureType.Plagued;

        private const int PlaguedImage = 10391, StepsToLive = 500, DoorReach = 2, Contagion = 2;
        private const FigureAction Leaving = FigureAction.Arriving, Wandering = (FigureAction)10;

        private const int MissionsWithoutSickness = 2, HealthOfThose = 75;
        private const int Most = 100, Step = 2, MonthsShut = 2;
        private const int FairHealth = 50, FearOfPlague = 40;
        private const int FarFromMarsh = 55;
        private const int PeopleToWarn = 300;
        private const int FirstDanger = 93; // line of the warnings, for the worst health when it falls. Those for when it rises come next
        private const int DangerLevels = 4;

        // What a house adds to the health of the city.
        private const int Mortuary = 25, Physician = 15, AnyFood = 10, MoreFood = 5, FedAndTreated = 40;

        // Small cities are healthier: up to these many people, what they gain.
        private static readonly (int People, int Gain)[] Gains =
            [(200, 100), (400, 90), (600, 80), (800, 70), (1000, 60), (1100, 50), (1200, 40), (1300, 30), (1400, 20), (1500, 10)];

        private readonly SavedCity _city = scene.City;
        private readonly SortedDictionary<Disaster, (int Type, (int X, int Y) Place)> _news = new(); // the last house of each kind

        /// <summary>People in a house of this type died of it.</summary>
        public event Action<Disaster, int, (int X, int Y)>? Struck;
        /// <summary>The people of a house died, whatever the reason.</summary>
        public event Action? Killed;
        /// <summary>The line of a warning about the health of the city.</summary>
        public event Action<int>? Warned;

        private IEnumerable<Building> Inhabited => _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 });

        public void TurnMonth()
        {
            _city.Ratings.Malarias = 0;
            bool isSafe = _city.File.Mission is >= 0 and < MissionsWithoutSickness;
            if (isSafe) _city.Ratings.Health = _city.Ratings.HealthDeserved = HealthOfThose;
            else
            {
                GrowRisks();
                if (scene.Random.Next(128) % 100 < FearOfPlague - _city.Ratings.Health) StartPlague(isSent: false);
                Change();
            }
            Reopen();
            if (isSafe) return;
            Spread();
            foreach (var (disaster, (type, place)) in _news) Struck?.Invoke(disaster, type, place);
            _news.Clear();
        }

        private void GrowRisks()
        {
            int people = 0, healthy = 0;
            bool hasWater = Has(Terrain.Water), hasMarsh = Has(Terrain.Marsh);
            foreach (var each in Inhabited.ToArray())
            {
                var house = each;
                people += house.Population;
                var model = scene.Models.House(house.Level);
                house.DiseaseRisk += model.Disease + 2 * (FairHealth - _city.Ratings.Health);
                house.WaterDistance = hasWater ? DistanceTo(Terrain.Water, house) : scene.Map.Size;
                house.MarshDistance = hasMarsh ? DistanceTo(Terrain.Marsh, house) : scene.Map.Size;
                house.MalariaRisk += MalariaIn(house, model);

                if (house.MalariaRisk == Building.WorstRisk) StartMalaria(house);
                else if (house.DiseaseRisk == Building.WorstRisk)
                {
                    Strike(house);
                    _news[Disaster.Disease] = (house.Type, (house.X, house.Y));
                }
                healthy += HealthOf(house) * house.Population / Most;
            }
            int gain = Gains.Where(each => _city.Population < each.People).Select(each => each.Gain).FirstOrDefault();
            _city.Ratings.HealthDeserved = gain + (people > 0 ? healthy * Most / people : 0);
        }

        private int MalariaIn(Building house, HouseModel model)
        {
            const int humid = 0, desert = 2;
            int water = scene.Map.Climate == humid ? 1 : house.WaterDistance;
            var (more, share) = scene.Map.Climate == desert ? (8, 2) : (16, 1);
            return (model.Malaria - _city.Ratings.Health + 2 * (FarFromMarsh - house.MarshDistance) - water + more) / share;
        }

        private static int HealthOf(Building house)
        {
            bool isTreated = house.Physician > 0, isFed = house.FoodsEaten > 0;
            return (house.Mortuary > 0 ? Mortuary : 0) + (isTreated ? Physician : 0) + (isFed ? AnyFood : 0)
                + (house.FoodsEaten > 1 ? MoreFood : 0) + (house.FoodsEaten > 2 ? MoreFood : 0) + (isFed && isTreated ? FedAndTreated : 0);
        }

        /// <summary>The health goes a step towards what the city deserves, and people hear of it if it is low.</summary>
        private void Change()
        {
            int before = _city.Ratings.Health, deserved = _city.Ratings.HealthDeserved;
            if (before == deserved) return;
            bool isBetter = before < deserved;
            int now = isBetter ? Math.Min(before + Step, deserved) : Math.Max(before - Step, deserved);
            _city.Ratings.Health = Math.Clamp(now, 0, Most);

            int level = now / 10;
            bool isNews = level != before / 10 && _city.Population > PeopleToWarn;
            if (level >= DangerLevels) return;
            // The line for the worst health is only for when it falls.
            if (isBetter ? isNews && level > 0 : isNews || level < 2) Warned?.Invoke(FirstDanger + level + (isBetter ? DangerLevels - 1 : 0));
        }

        /// <summary>The plague starts in the house with the worst risk of disease. One sent by a god does not need any risk.</summary>
        public void StartPlague(bool isSent)
        {
            var houses = Inhabited.ToArray();
            if (houses.Length == 0) return;
            var house = houses.MaxBy(b => b.DiseaseRisk);
            if (house.DiseaseRisk == 0)
            {
                if (!isSent) return;
                house = houses[scene.Random.Next(houses.Length)];
            }
            Strike(house);
            _city.Ratings.Plagues++;
            _news[Disaster.Plague] = (house.Type, (house.X, house.Y));
            if (walking.Appear(Plagued, (house.X, house.Y), FigureAction.Waiting) is not { } figure) return;
            figure.Image    = PlaguedImage;
            figure.Building = house.Id;
            figure.IsHidden = true;
        }

        private void StartMalaria(Building house)
        {
            Strike(house);
            _city.Ratings.Malarias++;
            _news[Disaster.Malaria] = (house.Type, (house.X, house.Y));

            const int healthPerCell = 20, farthest = 4;
            bool isWarm = _city.CurrentMonth is >= 9 and <= 11;
            int reach = Math.Min(farthest, (Most - _city.Ratings.Health) / healthPerCell + (isWarm ? 1 : 0));
            if (reach <= 0) return;
            foreach (var each in scene.BuildingsAround(house.X, house.Y, 1, reach).Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                var near = each;
                near.MonthsToMalaria = Math.Max(Math.Abs(near.X - house.X), Math.Abs(near.Y - house.Y));
            }
        }

        private void Spread()
        {
            foreach (var each in Inhabited.Where(b => b.MonthsToMalaria > 0).ToArray())
            {
                var house = each;
                if (--house.MonthsToMalaria == 0) Strike(house);
            }
        }

        /// <summary>Everyone in the house dies, and nobody lives there for some months.</summary>
        private void Strike(Building house)
        {
            house.IsSick = true;
            Empty(house, MonthsShut);
            house.DiseaseRisk = house.MalariaRisk = 0;
            Killed?.Invoke();
        }

        /// <summary>Nobody lives there for some months.</summary>
        public void Empty(Building house, int months)
        {
            _city.People.Remove(house.Population, scene.Random);
            house.Population = 0;
            house.Room       = 0;
            house.Immigrant  = 0;
            house.MonthsShut = months;
        }

        private void Reopen()
        {
            foreach (var each in _city.Buildings().Where(b => b.IsHouse && b.MonthsShut > 0))
            {
                var house = each;
                if (--house.MonthsShut == 0) house.Misfortune = Misfortune.None;
            }
        }

        /// <summary>One of the sick leaves the house and wanders until dying, taking the plague to every house on the way.</summary>
        public void Move(Figure figure)
        {
            var home = _city.Building(figure.Building);
            switch (figure.Action)
            {
                case FigureAction.Waiting when Paths.ClosestRoad(scene.Map, home.X, home.Y, home.Size, DoorReach) is { } road:
                    figure.Action = Leaving;
                    Walking.Aim(figure, road);
                    return;
                case Leaving when walking.Approach(figure): return;
                case Leaving:
                    figure.Action   = Wandering;
                    figure.IsHidden = false;
                    walking.StartRoaming(figure, home, StepsToLive);
                    return;
                case Wandering when walking.Roam(figure):
                    if (Walking.IsAtCrossing(figure))
                        foreach (var house in scene.BuildingsAround(figure.At.X, figure.At.Y, 1, Contagion).Where(b => b is { IsHouse: true, Population: > 0, IsSick: false }).ToArray())
                            Strike(house);
                    Walking.Animate(figure, PlaguedImage);
                    return;
                default:
                    _city.FigureStore.Delete(figure);
                    return;
            }
        }

        /// <summary>Herbalists end the plague of those they meet, and so do the priests of Bast if there is an altar to it.</summary>
        public void Meet(Figure figure)
        {
            if (figure.Type is not (Plagued or Services.Herbalist or Services.Priest)) return;
            foreach (var other in _city.FiguresAt(figure.At.X, figure.At.Y).ToArray())
            {
                var (sick, healer) = figure.Type == Plagued ? (figure, other) : (other, figure);
                if (sick is not { Type: Plagued, Action: Wandering } || !Heals(healer)) continue;
                _city.FigureStore.Delete(sick);
                if (sick.Id == figure.Id) return;
            }
        }

        private bool Heals(Figure figure) => figure.Type == Services.Herbalist
            || figure.Type == Services.Priest && BuildingCatalog.GodOf(_city.Building(figure.Building).Type) == Gods.Bast && TempleComplexes.IsOf(_city, Gods.Bast, TempleComplex.HasAltar);

        private bool Has(Terrain terrain)
        {
            for (int y = 0; y < scene.Map.Size; y++)
                for (int x = 0; x < scene.Map.Size; x++)
                    if (Is(terrain, x, y)) return true;
            return false;
        }

        private bool Is(Terrain terrain, int x, int y) =>
            scene.Map.Contains(x, y) && (scene.Map.TerrainAt(x, y) & (terrain | Terrain.Unmapped)) is not 0 and var found && (found & Terrain.Unmapped) == 0;

        /// <summary>
        /// How far the terrain is. As in the original, that is the first cell found around ever larger squares, clockwise
        /// from the north corner, and not always the closest one.
        /// </summary>
        private int DistanceTo(Terrain terrain, Building house)
        {
            if (Is(terrain, house.X, house.Y)) return 0;
            for (int reach = 1; reach < scene.Map.Size; reach++)
            {
                var (x, y) = (-reach, -reach);
                foreach (var side in new[] { (X: 1, Y: 0), (X: 0, Y: 1), (X: -1, Y: 0), (X: 0, Y: -1) })
                    for (int i = 0; i < 2 * reach; i++, x += side.X, y += side.Y)
                        if (Is(terrain, house.X + x, house.Y + y)) return (int)Math.Sqrt(x * x + y * y);
            }
            return scene.Map.Size;
        }
    }
}
