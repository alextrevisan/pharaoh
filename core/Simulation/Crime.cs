using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Houses where unhappy people turn to crime, the thieves that leave them for the places with money and the
    /// constables who fight a thief when they come across one.
    /// </summary>
    internal class Crime(CityScene scene, Walking walking)
    {
        public const int Thief = FigureType.Thief, Constable = FigureType.Constable;

        private const FigureAction ToMoney = (FigureAction)9, RobbingMiner = (FigureAction)10;

        // The better the mood, the more the risk of crime goes down each day.
        private const int CalmMood = 80, MoodPerCrime = 5;
        private const int DaysBetweenCrimes = 10, PeoplePerThief = 50, MostRobbers = 3;
        private const int DoorReach = 2, SouthEast = 4, ThiefSpeed = 2;
        private const int ShortestPlan = 10, PlanDelays = 16, LastStepOfPlan = 40, StepsToRob = 10;
        private const int SharePerLevel = 3, MinerLoss = 100;

        private const int ThiefImage = 2656;

        // Lines of the warnings.
        private const int PalaceRobbed = 100, MansionRobbed = 101, TaxOfficeRobbed = 195, CourthouseRobbed = 196, MinerRobbed = 201,
            MansionPlundered = 197, PalacePlundered = 198, TaxOfficePlundered = 199, CourthousePlundered = 200;

        // By difficulty.
        private static readonly int[] PlunderPercents = [0, 15, 30, 60, 100];

        // How much of the treasury each kind of place keeps, in proportion.
        private const int TaxOfficeShare = 2, CourthouseShare = 3, PalaceShare = 50;

        private readonly SavedCity _city = scene.City;
        private int _daysWithoutCrimes;

        /// <summary>Those who go for the tombs, while there is something in them.</summary>
        public TombRobbers? Robbers { get; set; }
        private bool HaveRobbersWork => Robbers is { HaveWork: true };

        /// <summary>The line of a warning about a robbery.</summary>
        public event Action<int>? Warned;

        private const int PeaceOfRa = 2;

        /// <summary>Another day of peace or discontent in each house.</summary>
        public void Grow()
        {
            int change = (CalmMood - _city.People.Mood) / MoodPerCrime - (TempleComplexes.IsOf(_city, Gods.Ra, TempleComplex.HasAltar) ? PeaceOfRa : 0);
            foreach (var each in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                var house = each;
                house.CrimeRisk += change;
            }
        }

        /// <summary>From time to time, thieves leave the worst houses. The first ones rob tombs, if there is any.</summary>
        public void Break()
        {
            if (++_daysWithoutCrimes < DaysBetweenCrimes) return;
            _daysWithoutCrimes = 0;
            int most = _city.Population / PeoplePerThief, robbers = HaveRobbersWork ? MostRobbers : 0;
            foreach (var each in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0, CrimeRisk: Building.WorstRisk }).Take(most).ToArray())
            {
                var house = each;
                SendThief(house, robbers-- > 0);
                house.CrimeRisk = scene.Models.House(house.Level).LeastCrime;
            }
        }

        /// <summary>Thieves leave the houses with the highest risk, however low it is.</summary>
        public void Break(int thieves)
        {
            for (int i = 0; i < thieves; i++)
            {
                var worst = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0, CrimeRisk: > 0 } && !HasThief(b))
                    .OrderByDescending(b => b.CrimeRisk).FirstOrNull();
                if (worst is not { } house) return;
                SendThief(house, HaveRobbersWork);
            }
        }

        private bool HasThief(Building house) => house.Walker != 0 && _city.Figures().Any(f => f.Id == house.Walker && f.Type is Thief or TombRobbers.Robber && f.Building == house.Id);

        private void SendThief(Building house, bool robsTombs)
        {
            if (HasThief(house)) return;
            house.Walker = 0;
            if (Paths.ClosestRoad(scene.Map, house.X, house.Y, house.Size, DoorReach) is not { } road
                || walking.Appear(robsTombs ? TombRobbers.Robber : Thief, road, FigureAction.Waiting) is not { } thief) return;
            house.Walker    = thief.Id;
            thief.Building  = house.Id;
            thief.Direction = SouthEast;
            thief.Wait      = ShortestPlan + house.Delay % PlanDelays;
            thief.Image     = (robsTombs ? Fighters.TombRobberWalk : ThiefImage) + SouthEast;
        }

        /// <summary>Shares the treasury out among the places that keep it, for thieves to choose.</summary>
        public void ShareMoney()
        {
            var places = _city.Buildings().Where(b => ShareOf(b.Type) > 0).ToArray();
            int shares = places.Sum(place => ShareOf(place.Type));
            foreach (var each in places)
            {
                var place = each;
                place.Money = (int)((long)Math.Max(0, _city.Funds) * ShareOf(place.Type) / shares);
            }
            foreach (var each in _city.Buildings().Where(b => BuildingCatalog.IsMansion(b.Type)))
            {
                var mansion = each;
                mansion.Money = Math.Max(0, _city.Family.Savings);
            }
        }

        private static int ShareOf(int type) => type switch
        {
            _ when BuildingCatalog.IsPalace(type)                        => PalaceShare,
            BuildingCatalog.TaxCollector or BuildingCatalog.TaxCollector + 1 => TaxOfficeShare,
            BuildingCatalog.Courthouse                                   => CourthouseShare,
            _                                                            => 0,
        };

        public void Move(Figure thief)
        {
            switch (thief.Action)
            {
                case FigureAction.Waiting:
                    Walking.Animate(thief, ThiefImage);
                    if (++thief.Wait <= LastStepOfPlan) return;
                    if (ChoosePlace(thief) is not { } place || !walking.Head(thief, place.Road))
                    {
                        _city.FigureStore.Delete(thief);
                        return;
                    }
                    thief.Target = place.Id;
                    thief.Wait   = 0;
                    thief.Action = ToMoney;
                    return;
                case ToMoney:
                    for (int i = 0; i < ThiefSpeed; i++)
                        if (!walking.Walk(thief))
                        {
                            Steal(_city.Building(thief.Target));
                            _city.FigureStore.Delete(thief);
                            return;
                        }
                    Walking.Animate(thief, ThiefImage);
                    return;
                case RobbingMiner:
                    if (++thief.Wait <= StepsToRob) return;
                    Record(MinerLoss);
                    Warned?.Invoke(MinerRobbed);
                    break;
            }
            _city.FigureStore.Delete(thief);
        }

        /// <summary>The closest place with money that can be reached.</summary>
        private Building? ChoosePlace(Figure thief)
        {
            if (_city.Funds <= 0) return null;
            Building? closest = null;
            int shortest = int.MaxValue;
            foreach (var place in _city.Buildings().Where(b => (ShareOf(b.Type) > 0 || BuildingCatalog.IsMansion(b.Type)) && b is { HasRoad: true, Money: > 0 }))
            {
                if (Paths.Find(scene.Map, thief.At, place.Road, false) is not { } path || path.Length >= shortest) continue;
                (closest, shortest) = (place, path.Length);
            }
            return closest;
        }

        private void Steal(Building place)
        {
            bool isMansion = BuildingCatalog.IsMansion(place.Type);
            if (!place.InUse || ShareOf(place.Type) == 0 && !isMansion) return;
            int amount = place.Money * SharePerLevel * (_city.Difficulty + 1) / 100;
            if (amount <= 0) return;
            if (isMansion)
            {
                _city.Family.Lose(amount);
                ShareMoney();
                Warned?.Invoke(MansionRobbed);
                return;
            }
            Record(amount);
            _city.Funds -= amount;
            ShareMoney();
            Warned?.Invoke(BuildingCatalog.IsPalace(place.Type) ? PalaceRobbed : place.Type == BuildingCatalog.Courthouse ? CourthouseRobbed : TaxOfficeRobbed);
        }

        /// <summary>Enemies who bring down a place with money take part of it, more of it in the harder levels.</summary>
        public void Plunder(Building place)
        {
            bool isMansion = BuildingCatalog.IsMansion(place.Type);
            if (!isMansion && ShareOf(place.Type) == 0) return;
            int amount = (isMansion ? _city.Family.Savings : place.Money) * PlunderPercents[_city.Difficulty] / 100;
            if (amount == 0) return;
            if (isMansion)
            {
                _city.Family.Lose(amount);
                Warned?.Invoke(MansionPlundered);
                return;
            }
            Record(amount);
            _city.Funds -= amount;
            ShareMoney();
            Warned?.Invoke(BuildingCatalog.IsPalace(place.Type) ? PalacePlundered : place.Type == BuildingCatalog.Courthouse ? CourthousePlundered : TaxOfficePlundered);
        }

        private void Record(int amount)
        {
            _city.CountRobbery(amount);
            _city.Accounts.Add(Entry.Theft, amount);
        }

        /// <summary>When a thief and the man who takes the gold of a mine get to the same cell, the thief robs them.</summary>
        public void Meet(Figure figure)
        {
            if (!IsConcerned(figure)) return;
            foreach (var other in _city.FiguresAt(figure.At.X, figure.At.Y).ToArray())
            {
                if (other.Id == figure.Id || !IsConcerned(other)) continue;
                var (thief, man) = figure.Type == Thief ? (figure, other) : (other, figure);
                if (thief.Type != Thief || man.Type != Carts.Man) continue;
                thief.Action = RobbingMiner;
                thief.Wait   = 0;
                if (_city.Building(man.Building) is { InUse: true } mine && mine.Walker == man.Id) mine.Walker = 0;
                _city.FigureStore.Delete(man);
                return;
            }
        }

        private static bool IsConcerned(Figure figure) => figure.InUse && !Combat.IsFighting(figure)
            && (figure.Type == Thief && figure.Action != RobbingMiner || figure.Type == Carts.Man && figure.Resource == Building.Gold && figure.Amount > 0);
    }
}
