using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What a god does to the city, in the order in which it is considered.</summary>
    internal enum Deed { GreatBlessing = 1, SmallBlessing, Wrath, Displeasure }

    /// <summary>
    /// How the gods feel about the city, from 0 to 100, and what they do about it. Each day the mood takes a step
    /// towards what the temples and festivals deserve and one of the gods grows kinder or angrier. Each month one of
    /// them may act.
    /// </summary>
    internal class Gods(CityScene scene, Storage storage, Ratings ratings, Fires fires, Flood flood, Farming farming, Festivals festivals, Health health, Immigration immigration)
    {
        public const int Osiris = 0, Ra = 1, Ptah = 2, Seth = 3, Bast = 4;
        /// <summary>The mood of Bast for the lesson about entertainment.</summary>
        public const int BastToEntertain = 40;

        private const int Neutral = 50, Most = 100, BeforeLesson = 30;
        private const int PeoplePerTemple = 750, PeoplePerShrine = 300, PeoplePerComplex = 8000; // half for the patron, but not of the complex
        private const int GoodOfFestival = 12, LongestMemory = 40;
        private const int Full = 50, Enough = 20; // of kindness or anger, for a large deed and for a small one
        private const int RecentFestival = 15, FestivalToForgive = 3;
        private const int LargeStep = 30, SmallStep = 12;
        private const int Year = 12;
        private const int Horror = -15;

        // People for the moods to go this far from neutral.
        private static readonly (int People, int Reach)[] Reaches = [(400, 0), (450, 10), (500, 20), (550, 30), (600, 40)];

        // How fast it goes in each level of difficulty, from a mood on for kindness and up to a mood for anger.
        private static readonly (int Mood, int[] Steps)[] Kindness = [(90, [6, 4, 2, 1, 1]), (80, [3, 2, 1, 1, 0]), (70, [2, 1, 0, 0, 0])];
        private static readonly (int Mood, int[] Steps)[] Anger    = [(10, [1, 1, 2, 4, 5]), (20, [0, 1, 1, 2, 3]), (30, [0, 0, 0, 1, 2])];

        // What Ptah adds to in a storage yard, the workshops he supplies and the industries he destroys.
        private const int Gems = 18, Clay = 11, Flax = 16, Linen = 17, Luxuries = 19;
        private static readonly int[] Precious   = [Gems, Clay, Building.Pottery, Flax, Linen, Luxuries];
        private static readonly int[] Supplied   = [74, 111, 113];
        private static readonly int[] Industries = [161, 162, 109, .. Supplied];
        private const int FullWorkshop = 200;

        private const int BestHouses = 20;
        private const int FrogsReach = 65, FrogsMonths = 6; // the reach is a percentage of the people
        private const int KilledByHail = 76;

        private readonly SavedCity _city = scene.City;

        /// <summary>Whether the god helps to build a monument instead of blessing the city, with a large blessing or a small one.</summary>
        public Func<int, bool, bool> HelpsToBuild { get; set; } = (_, _) => false;

        /// <summary>A god did something, told by the message with this number.</summary>
        public event Action<int>? Acted;

        private bool Knows(int god) => _city.Permissions.RoleOf(god) != 0;

        private IEnumerable<int> Known => Enumerable.Range(0, BuildingCatalog.Gods).Where(Knows);

        /// <summary>A day passes.</summary>
        public void Update()
        {
            // The missions that come before the lesson have no gods.
            if (_city.File.Mission >= 0 && _city.Permissions is { IsFirstMission: true } or { IsSecondMission: true } && !_city.Permissions.WasGiven(Lesson.Gods))
            {
                for (int god = 0; god < BuildingCatalog.Gods; god++)
                {
                    _city.SetDivine(Divine.Deserved, god, BeforeLesson);
                    _city.SetDivine(Divine.Mood, god, BeforeLesson);
                }
                return;
            }
            foreach (int god in Known)
            {
                int deserved = Deserved(god), mood = _city.DivineOf(Divine.Mood, god);
                _city.SetDivine(Divine.Deserved, god, deserved);
                _city.SetDivine(Divine.Mood, god, mood + Math.Sign(deserved - mood));
            }
            Feel(scene.Random.Next(BuildingCatalog.Gods));
            foreach (int god in Enumerable.Range(0, BuildingCatalog.Gods))
            {
                if (_city.DivineOf(Divine.Mood, god) < Neutral) _city.SetDivine(Divine.Kindness, god, 0);
                if (_city.DivineOf(Divine.Mood, god) > Neutral) _city.SetDivine(Divine.Anger, god, 0);
            }
            if (_city.CurrentDay == 0) TurnMonth();
        }

        /// <summary>The percentage of the people that the places of a god are enough for. The patron asks for twice as many.</summary>
        internal static int CoverageOf(SavedCity city, int god)
        {
            if (city.Population <= 0) return 0;
            int share     = city.Permissions.RoleOf(god) == Permissions.Patron ? 2 : 1;
            int temples   = city.Buildings().Count(b => b.Type == BuildingCatalog.FirstTemple + god && b.Workers > 0);
            int shrines   = city.Buildings().Count(b => b.Type == BuildingCatalog.FirstShrine + god && IsReached(city.Map, b));
            bool hasGreat = city.Buildings().Any(b => b.Type == BuildingCatalog.FirstComplex + god && b.Workers > 0);
            long served   = ((long)temples * PeoplePerTemple + shrines * PeoplePerShrine) / share + (hasGreat ? PeoplePerComplex : 0);
            return (int)Math.Min(Most, served * 100 / city.Population);
        }

        /// <summary>Nobody works in a shrine, but there must be a road in a straight line of up to 2 cells.</summary>
        internal static bool IsReached(CityMap map, Building shrine) => IsReached(map, (shrine.X, shrine.Y));
        internal static bool IsReached(CityMap map, (int X, int Y) shrine)
        {
            return Enumerable.Range(1, 2).Any(far => IsRoad(0, -far) || IsRoad(far, 0) || IsRoad(0, far) || IsRoad(-far, 0));

            bool IsRoad(int right, int down) =>
                map.Contains(shrine.X + right, shrine.Y + down) && (map.TerrainAt(shrine.X + right, shrine.Y + down) & Terrain.Road) != 0;
        }

        /// <summary>What the temples and shrines, and the time since the last festival, are worth.</summary>
        private int Deserved(int god)
        {
            int reach = _city.Population >= Reaches[^1].People ? Neutral : Reaches.First(each => _city.Population < each.People).Reach;
            int deserved = CoverageOf(_city, god) + GoodOfFestival - Math.Min(LongestMemory, _city.MonthsSinceFestival(god));
            return Math.Clamp(deserved, Neutral - reach, Neutral + reach);
        }

        private void Feel(int god)
        {
            if (!Knows(god)) return;
            int mood = _city.DivineOf(Divine.Mood, god);
            if (mood >= Neutral)
            {
                int kinder = Kindness.Where(each => mood >= each.Mood).Select(each => each.Steps[_city.Difficulty]).FirstOrDefault();
                _city.SetDivine(Divine.Kindness, god, Math.Min(Full, _city.DivineOf(Divine.Kindness, god) + kinder));
                _city.SetDivine(Divine.Anger, god, 0);
                return;
            }
            int angrier = Anger.Where(each => mood <= each.Mood).Select(each => each.Steps[_city.Difficulty]).FirstOrDefault();
            _city.SetDivine(Divine.Kindness, god, 0);
            _city.SetDivine(Divine.Anger, god, Math.Min(Full, _city.DivineOf(Divine.Anger, god) + angrier));
        }

        private void TurnMonth()
        {
            foreach (var effect in Enum.GetValues<DivineEffect>())
                if (effect < DivineEffect.StrikesEnemies && _city.MonthsOf(effect) > 0) _city.SetMonthsOf(effect, _city.MonthsOf(effect) - 1);
            foreach (int god in Known) _city.SetMonthsSinceFestival(god, _city.MonthsSinceFestival(god) + 1);
            health.TurnMonth();
            festivals.TurnMonth();

            int chosen = scene.Random.Next(BuildingCatalog.Gods);
            if (Knows(chosen) && Choose(chosen) is { } deed) Act(chosen, deed);
        }

        private Deed? Choose(int god)
        {
            int kindness = _city.DivineOf(Divine.Kindness, god), anger = _city.DivineOf(Divine.Anger, god), months = _city.MonthsSinceFestival(god);
            if (months < RecentFestival && kindness >= Enough) return kindness >= Full ? Deed.GreatBlessing : Deed.SmallBlessing;
            if (months > FestivalToForgive && anger >= Enough) return anger >= Full ? Deed.Wrath : Deed.Displeasure;
            return null;
        }

        /// <summary>The god does something, and calms down.</summary>
        internal void Act(int god, Deed deed)
        {
            bool isGood = deed is Deed.GreatBlessing or Deed.SmallBlessing;
            _city.SetDivine(isGood ? Divine.Kindness : Divine.Anger, god, 0);
            int step = deed is Deed.GreatBlessing or Deed.Wrath ? LargeStep : SmallStep;
            _city.SetDivine(Divine.Mood, god, _city.DivineOf(Divine.Mood, god) + (isGood ? -step : step));
            if (isGood && HelpsToBuild(god, deed == Deed.GreatBlessing)) return;
            Acted?.Invoke(deed switch
            {
                Deed.GreatBlessing => BlessGreatly(god),
                Deed.SmallBlessing => BlessALittle(god),
                Deed.Wrath         => Rage(god),
                _                  => Grumble(god),
            });
        }

        private bool Toss() => scene.Random.Next(2) == 0;

        // Each of these gives the number of the message.

        private int BlessGreatly(int god)
        {
            switch (god)
            {
                case Osiris when Toss():
                    _city.SetMonthsOf(DivineEffect.DoubleHarvest, 1);
                    return 295;
                case Osiris:
                    flood.Improve(20 + 10 * scene.Random.Next(3));
                    return 340;
                case Ra when Toss():
                    _city.SetMonthsOf(DivineEffect.DearExports, Year);
                    return 296;
                case Ra:
                    ratings.ChangeKingdom(15);
                    return 329;
                case Ptah: return FillYard() ? 297 : 145;
                case Seth:
                    _city.SetMonthsOf(DivineEffect.StrikesEnemies, 10);
                    return 298;
                default:
                    FillHouses();
                    return 299;
            }
        }

        private int BlessALittle(int god)
        {
            switch (god)
            {
                case Osiris:
                    flood.Improve(5 + 5 * scene.Random.Next(4));
                    return 321;
                case Ra when Toss():
                    _city.SetMonthsOf(DivineEffect.MoreTrade, Year);
                    return 331;
                case Ra:
                    ratings.ChangeKingdom(5);
                    return 322;
                case Ptah:
                    SupplyWorkshops();
                    return 323;
                case Seth:
                    _city.SetMonthsOf(DivineEffect.ProtectsSoldiers, 10);
                    return 324;
                default:
                    festivals.HoldForBast();
                    return 325;
            }
        }

        private int Rage(int god)
        {
            switch (god)
            {
                case Osiris when Toss():
                    flood.Improve(-20 - 10 * scene.Random.Next(3));
                    return 140;
                case Osiris:
                    farming.ExpectLocusts();
                    _city.ChangeSpirits(Horror);
                    return 147;
                case Ra:
                    switch (scene.Random.Next(9))
                    {
                        case < 3:
                            _city.SetMonthsOf(DivineEffect.MuchLessTrade, Year);
                            return 332;
                        case < 5:
                            ratings.ChangeKingdom(-15);
                            return 280;
                        default:
                            _city.SetMonthsOf(DivineEffect.NoTrade, Year);
                            return 333;
                    }
                case Ptah when Toss(): return DestroyIndustry() ? 142 : 141;
                case Ptah:
                    SendFrogs();
                    _city.ChangeSpirits(Horror);
                    return 148;
                case Seth when Toss(): return 281; // there are no ships to sink yet
                case Seth:
                    Hail();
                    _city.ChangeSpirits(Horror);
                    return 149;
                default:
                    foreach (var house in _city.Buildings().Where(b => b.IsHouse).OrderByDescending(b => b.Level).Take(BestHouses).ToArray()) fires.Raze(house);
                    return 144;
            }
        }

        private int Grumble(int god)
        {
            switch (god)
            {
                case Osiris when Toss():
                    _city.SetMonthsOf(DivineEffect.DeadlyFlood, 1);
                    return 290;
                case Osiris:
                    flood.Improve(-5 - 5 * scene.Random.Next(4));
                    return 341;
                case Ra when Toss():
                    _city.SetMonthsOf(DivineEffect.LessTrade, Year);
                    return 334;
                case Ra:
                    ratings.ChangeKingdom(-5);
                    return 291;
                case Ptah:
                    var yards = _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();
                    if (yards.Length == 0) return 141;
                    fires.Raze(yards.MaxBy(yard => storage.SpacesOf(yard).Sum(space => space.Goods)));
                    return 292;
                case Seth: return 143; // there are no forts yet
                default:
                    health.StartPlague(isSent: true);
                    return 294;
            }
        }

        /// <summary>The yard with the least of the precious goods gets as much as it may have of the scarcest of them.</summary>
        private bool FillYard()
        {
            var yards = (from yard in _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard)
                let stock = Precious.Sum(resource => storage.StockOf(yard, resource))
                where stock > 0
                orderby stock
                select yard).ToArray();
            if (yards.Length == 0) return false;
            int scarcest = Precious.Where(resource => storage.StockOf(yards[0], resource) > 0).MinBy(resource => storage.StockOf(yards[0], resource));
            storage.Add(yards[0], scarcest, storage.RoomFor(yards[0], scarcest));
            return true;
        }

        private int? AnyOf(int[] types)
        {
            var present = types.Where(type => _city.Buildings().Any(b => b.Type == type)).ToArray();
            return present.Length == 0 ? null : present[scene.Random.Next(present.Length)];
        }

        private void SupplyWorkshops()
        {
            var type = AnyOf(Supplied);
            foreach (var each in _city.Buildings().Where(b => b.Type == type))
            {
                var workshop = each;
                workshop.Goods = Math.Max(workshop.Goods, FullWorkshop);
            }
        }

        private bool DestroyIndustry()
        {
            if (AnyOf(Industries) is not { } type) return false;
            foreach (var building in _city.Buildings().Where(b => b.Type == type).ToArray()) fires.Raze(building);
            return true;
        }

        /// <summary>Houses and bazaars get more of what they already have.</summary>
        private void FillHouses()
        {
            const int foodPerPerson = 6, loadOfFirstFood = 800, loadOfFood = 600, loadOfGoods = 400, mostInBazaar = 20000;
            int[] goods = [Building.Pottery, Building.Beer, Linen, Luxuries];
            foreach (var building in _city.Buildings())
                if (building.IsHouse)
                {
                    for (int food = 1; food <= Building.FoodKinds; food++)
                        if (building.FoodStock(food) > 0) building.AddFood(food, building.Population * foodPerPerson - building.FoodStock(food));
                    var model = scene.Models.House(building.Level);
                    int share = 2 * (building.Size > 1 ? 4 : 1);
                    foreach (int good in goods)
                        if (building.GoodStock(good) > 0) building.SetGoodStock(good, share * NeedOf(model, good));
                }
                else if (building.Type == BuildingCatalog.Bazaar)
                    foreach (int resource in Enumerable.Range(1, Building.FoodKinds).Concat(goods))
                    {
                        int stock = building.BazaarStock(resource), load = resource == 1 ? loadOfFirstFood : resource <= Building.FoodKinds ? loadOfFood : loadOfGoods;
                        if (stock > 0) building.AddToBazaar(resource, Math.Min(mostInBazaar, Math.Max(load, stock * 2)) - stock);
                    }
        }

        private static int NeedOf(HouseModel model, int good) => good switch
        {
            Building.Pottery => model.Pottery,
            Building.Beer    => model.Beer,
            Linen            => model.Linen,
            _                => model.Luxuries,
        };

        /// <summary>Drives people out of the best houses, up to a part of the city.</summary>
        private void SendFrogs()
        {
            int left = _city.Population * FrogsReach / 100;
            foreach (var house in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }).OrderByDescending(b => b.Type).ToArray())
            {
                left -= house.Population;
                if (left < 0) return;
                if (!Toss()) continue;
                var fled = house;
                immigration.Evict(fled, fled.Population);
                health.Empty(fled, FrogsMonths);
                fled.Misfortune = Misfortune.Frogs;
            }
        }

        /// <summary>Kills people in the streets, but not those of caravans, ships and monuments.</summary>
        private void Hail()
        {
            foreach (var figure in _city.Figures().ToArray())
            {
                if (Hunting.IsAnimal(figure.Type) || figure.Type is Caravans.Leader or Caravans.Donkey or Ships.Ship or Fishing.Boat or Monuments.Bricklayer or Monuments.Puller or Monuments.Sled
                    || scene.Random.Next(100) >= KilledByHail) continue;
                foreach (var each in _city.Buildings())
                {
                    var building = each;
                    if (building.IsHouse)
                    {
                        if (building.Immigrant == figure.Id) building.Immigrant = 0;
                        continue;
                    }
                    if (building.Walker == figure.Id) building.Walker = 0;
                    if (building.Recruiter == figure.Id) building.Recruiter = 0;
                }
                _city.DeleteFigure(figure);
            }
        }
    }
}
