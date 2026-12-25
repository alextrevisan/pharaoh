using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Houses where unhappy people turn to crime, the thieves that leave them for the places with money, and the
    /// constables who fight a thief when they come across one.
    /// </summary>
    internal class Crime(CityScene scene, Walking walking, int difficulty)
    {
        public const int Thief = 23, Constable = 88;

        private const FigureAction Dying = (FigureAction)4, Fighting = (FigureAction)5, ToMoney = (FigureAction)9, RobbingMiner = (FigureAction)10;

        // The better the mood, the more the risk of crime goes down each day.
        private const int CalmMood = 80, MoodPerCrime = 5;
        private const int DaysBetweenCrimes = 10, PeoplePerThief = 50;
        private const int DoorReach = 2, SouthEast = 4, ThiefSpeed = 2;
        private const int ShortestPlan = 10, PlanDelays = 16, LastStepOfPlan = 40, StepsToRob = 10;
        private const int SharePerLevel = 3, MinerLoss = 100;

        private const int BlowEvery = 12, FirstBlow = 24, ConstableBlow = 5, ThiefStrength = 10, MostFoes = 2;
        private const int StepsToVanish = 128;

        private const int ThiefImage = 2656, DyingImage = 2752, ConstableFightImage = 1984;

        // Lines of the warnings.
        private const int PalaceRobbed = 100, TaxOfficeRobbed = 195, CourthouseRobbed = 196, MinerRobbed = 201;

        // How much of the treasury each kind of place keeps, in proportion.
        private const int TaxOfficeShare = 2, CourthouseShare = 3, PalaceShare = 50;

        private readonly SavedCity _city = scene.City;
        private int _daysWithoutCrimes;

        /// <summary>The line of a warning about a robbery.</summary>
        public event Action<int>? Warned;

        /// <summary>Another day of peace or discontent in each house.</summary>
        public void Grow()
        {
            int change = (CalmMood - _city.Mood) / MoodPerCrime;
            foreach (var each in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                var house = each;
                house.CrimeRisk += change;
            }
        }

        /// <summary>From time to time, thieves leave the worst houses.</summary>
        public void Break()
        {
            if (++_daysWithoutCrimes < DaysBetweenCrimes) return;
            _daysWithoutCrimes = 0;
            int most = _city.Population / PeoplePerThief;
            foreach (var each in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0, CrimeRisk: Building.WorstRisk }).Take(most).ToArray())
            {
                var house = each;
                SendThief(house);
                house.CrimeRisk = scene.Models.House(house.Level).LeastCrime;
            }
        }

        /// <summary>Thieves leave the houses with the highest risk, however low it is.</summary>
        public void Break(int thieves)
        {
            for (int i = 0; i < thieves; i++)
            {
                var worst = _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0, CrimeRisk: > 0 } && !HasThief(b))
                    .OrderByDescending(b => b.CrimeRisk).Select(b => (Building?)b).FirstOrDefault();
                if (worst is not { } house) return;
                SendThief(house);
            }
        }

        private bool HasThief(Building house) => house.Walker != 0 && _city.Figures().Any(f => f.Id == house.Walker && f.Type == Thief && f.Building == house.Id);

        private void SendThief(Building house)
        {
            if (HasThief(house)) return;
            house.Walker = 0;
            if (Paths.ClosestRoad(scene.Map, house.X, house.Y, house.Size, DoorReach) is not { } road
                || walking.Appear(Thief, road, FigureAction.Waiting) is not { } thief) return;
            house.Walker    = thief.Id;
            thief.Building  = house.Id;
            thief.Direction = SouthEast;
            thief.Wait      = ShortestPlan + house.Delay % PlanDelays;
            thief.Image     = ThiefImage + SouthEast;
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
                        _city.DeleteFigure(thief);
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
                            _city.DeleteFigure(thief);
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
            _city.DeleteFigure(thief);
        }

        /// <summary>The closest place with money that can be reached.</summary>
        private Building? ChoosePlace(Figure thief)
        {
            if (_city.Funds <= 0) return null;
            Building? closest = null;
            int shortest = int.MaxValue;
            foreach (var place in _city.Buildings().Where(b => ShareOf(b.Type) > 0 && b is { HasRoad: true, Money: > 0 }))
            {
                if (Paths.Find(scene.Map, thief.At, place.Road, false) is not { } path || path.Length >= shortest) continue;
                (closest, shortest) = (place, path.Length);
            }
            return closest;
        }

        private void Steal(Building place)
        {
            if (!place.InUse || ShareOf(place.Type) == 0) return;
            int amount = place.Money * SharePerLevel * (Math.Clamp(difficulty, 0, 4) + 1) / 100;
            if (amount <= 0) return;
            Record(amount);
            _city.Funds -= amount;
            ShareMoney();
            Warned?.Invoke(BuildingCatalog.IsPalace(place.Type) ? PalaceRobbed : place.Type == BuildingCatalog.Courthouse ? CourthouseRobbed : TaxOfficeRobbed);
        }

        private void Record(int amount)
        {
            _city.CountRobbery(amount);
            _city.Accounts.Add(Entry.Theft, amount);
        }

        /// <summary>
        /// When someone gets to a cell, a constable and a thief who are both there fight, and a thief robs the man who
        /// takes the gold of a mine.
        /// </summary>
        public void Meet(Figure figure)
        {
            if (!IsConcerned(figure) || IsFighting(figure)) return;
            foreach (var other in _city.FiguresAt(figure.At.X, figure.At.Y).ToArray())
            {
                if (other.Id == figure.Id || !IsConcerned(other)) continue;
                if ((figure.Type, other.Type) is (Thief, Constable) or (Constable, Thief))
                {
                    if (other.Action == Fighting && other.Foes >= MostFoes) continue;
                    Fight(figure, other);
                    return;
                }
                var (thief, man) = figure.Type == Thief ? (figure, other) : (other, figure);
                if (thief.Type != Thief || man.Type != Carts.Man || thief.Action == Fighting) continue;
                thief.Action = RobbingMiner;
                thief.Wait   = 0;
                if (_city.Building(man.Building) is { InUse: true } mine && mine.Walker == man.Id) mine.Walker = 0;
                _city.DeleteFigure(man);
                return;
            }
        }

        private static bool IsConcerned(Figure figure) =>
            figure.InUse && (figure.Type == Constable || figure.Type == Thief && figure.Action is not (Dying or RobbingMiner) || figure.Type == Carts.Man && figure.Resource == Building.Gold && figure.Amount > 0);

        private static void Fight(Figure attacker, Figure other)
        {
            int side = Array.IndexOf(Paths.Directions, (Math.Sign(other.Previous.X - attacker.Previous.X), Math.Sign(other.Previous.Y - attacker.Previous.Y)));
            if (side < 0) side = attacker.Direction % Paths.Directions.Length;
            Engage(attacker, other, side, BlowEvery);
            if (other.Action != Fighting) Engage(other, attacker, (side + Paths.Directions.Length / 2) % Paths.Directions.Length, 0);
            else
            {
                other.SecondFoe = attacker.Id;
                other.Foes      = MostFoes;
            }
        }

        private static void Engage(Figure figure, Figure foe, int side, int frame)
        {
            figure.ActionBefore = figure.Action;
            figure.Action       = Fighting;
            figure.FightSide    = (byte)side;
            figure.FightFrame   = (byte)frame;
            figure.Foe          = figure.FirstFoe = foe.Id;
            figure.Foes         = 1;
        }

        public static bool IsFighting(Figure figure) => figure.Type is Thief or Constable && figure.Action is Fighting or Dying;

        /// <summary>Another step of a fight, or of the end of who lost it.</summary>
        public void Fight(Figure figure)
        {
            if (figure.Action == Dying)
            {
                if (++figure.Wait >= StepsToVanish) _city.DeleteFigure(figure);
                else figure.Image = DyingImage + (figure.Wait / 2) switch { < 4 => figure.Wait / 2, < 16 => 4, < 36 => 5, _ => 6 };
                return;
            }
            if (!CanFight(figure.Foe) && figure.Foes > 1) (figure.Foe, figure.Foes) = (figure.Foe == figure.FirstFoe ? figure.SecondFoe : figure.FirstFoe, 1);
            if (!CanFight(figure.Foe))
            {
                figure.Action = figure.ActionBefore;
                figure.Foes   = 0;
                figure.Foe    = figure.FirstFoe = figure.SecondFoe = 0;
                return;
            }

            if (++figure.FightFrame >= FirstBlow)
            {
                bool isConstable  = figure.Type == Constable;
                figure.FightFrame = (byte)(isConstable ? BlowEvery : 0);
                if (isConstable) Hit(_city.Figure(figure.Foe)); // thieves do no harm
            }
            if (figure.Type == Constable)
                figure.Image = ConstableFightImage + figure.FightSide + Paths.Directions.Length * (Math.Max(0, figure.FightFrame - BlowEvery) / 2);
            else Walking.Animate(figure, ThiefImage);
        }

        private bool CanFight(int id) => id > 0 && _city.Figure(id) is { InUse: true, Type: Thief or Constable } foe && foe.Action != Dying;

        private static void Hit(Figure thief)
        {
            thief.Damage += ConstableBlow;
            if (thief.Damage <= ThiefStrength) return;
            thief.Action = Dying;
            thief.Wait   = 0;
        }
    }
}
