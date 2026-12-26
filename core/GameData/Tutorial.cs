using System;
namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What the first missions teach step by step. Each lesson unlocks buildings. Gods and entertainment are of the
    /// second one, industry and beautification of the third, and the last three of the fifth. The numbers are their places in the saved game.
    /// </summary>
    public enum Lesson { Fire, Food, Water, Collapse, Gods, Entertainment, Health, Industry, Beautification = 9, Education = 11, Trade = 12, Monuments = 13 }

    /// <summary>The numbers of the resources a city makes, and whether another one sells it now.</summary>
    internal sealed record CityResources(IReadOnlySet<int> Made, Func<int, bool> IsSold);

    /// <summary>Which buildings the city may have, by its scenario and by the lessons already given.</summary>
    public sealed class Permissions
    {
        // The scenario has one flag per line of this list.
        private const int FlagsAt = 1032, FlagCount = 46;

        /// <summary>Residents for the lesson about food.</summary>
        internal const int PeopleToFeed = 150;
        /// <summary>Food in a granary for the lesson about water.</summary>
        internal const int FoodToDrink = 400;
        /// <summary>Gold taken to the palace for the lessons about gods and entertainment.</summary>
        internal const int GoldToWorship = 500;
        /// <summary>Pottery in a storage yard for the lesson about beautification.</summary>
        internal const int PotteryToBeautify = 200;
        /// <summary>Bricks in the storage yards for the lesson about monuments.</summary>
        internal const int BricksToBuild = 100, Bricks = 12;
        /// <summary>The type of a spacious apartment, for the lesson about education.</summary>
        internal const int HouseToTeach = 19;

        // In the scenario, what each god is to the city. Zero for the unknown ones.
        private const int GodsAt = 10;

        private readonly byte[] _scenario, _lessons;
        private readonly byte[]? _details;
        private readonly CityResources? _resources;
        private const int FirstWithBrickworks = 7;
        private const int WithoutJewelers = 5;
        private readonly bool _isBeforeBrickworks, _isBeforeJewelers;

        internal Permissions(byte[] scenario, byte[] lessons, int mission = 0, byte[]? details = null,
            CityResources? resources = null) =>
            (_scenario, _lessons, _details, _resources, IsSecondMission, IsThirdMission, IsFifthMission, _isBeforeBrickworks, _isBeforeJewelers) =
            (scenario, lessons, details, resources, mission == 1, mission == 2, mission == 4, mission is >= 0 and < FirstWithBrickworks, mission == WithoutJewelers);

        public bool IsSecondMission { get; }
        public bool IsThirdMission { get; }
        public bool IsFifthMission { get; }

        /// <summary>The overseer of commerce and the map of the kingdom come with a lesson in the fifth mission.</summary>
        public bool CanTrade => !IsFifthMission || WasGiven(Lesson.Trade);

        /// <summary>The first mission allows nothing by itself: everything comes with the lessons.</summary>
        public bool IsFirstMission
        {
            get
            {
                for (int flag = 1; flag < FlagCount; flag++)
                    if (Has(flag)) return false;
                return true;
            }
        }

        public bool WasGiven(Lesson lesson) => _lessons[(int)lesson] != 0;
        internal void Give(Lesson lesson)
        {
            _lessons[(int)lesson] = 1;
            // What else the original writes with each one.
            foreach (int detail in lesson switch
                     {
                         Lesson.Food          => new[] { 0, 7 },
                         Lesson.Gods          => [10],
                         Lesson.Entertainment => [11],
                         Lesson.Industry      => [1],
                         Lesson.Education     => [9],
                         _                    => [],
                     })
                if (_details is { } details && detail < details.Length) details[detail] = 1;
        }

        /// <summary>Whether the lesson is one that this mission has yet to give.</summary>
        internal bool WillGive(Lesson lesson) => !WasGiven(lesson)
            && lesson switch
            {
                Lesson.Gods or Lesson.Entertainment      => IsSecondMission,
                Lesson.Health or Lesson.Industry or Lesson.Beautification => IsThirdMission,
                Lesson.Education or Lesson.Trade or Lesson.Monuments => IsFifthMission,
                _                                        => IsFirstMission,
            };

        /// <summary>From 0: Osiris, Ra, Ptah, Seth and Bast.</summary>
        private bool Knows(int god) => RoleOf(god) != 0;

        internal const int Patron = 2;
        /// <summary>What the god is to the city: 0 unknown, 1 known and 2 its patron.</summary>
        internal int RoleOf(int god) => _scenario[GodsAt + god * 2];

        /// <summary>The building is allowed, or will be once the lesson about it comes.</summary>
        internal bool WillAllow(int type) => Allows(type) || IsThirdMission && ThirdLessonOf(type) != null || IsFifthMission && FifthLessonOf(type) != null
            || IsFirstMission && LessonOf(type) != null;

        public bool Allows(int type) => IsFirstMission ? LessonOf(type) is { } lesson && WasGiven(lesson) || type == BuildingCatalog.Well
            : IsThirdMission && ThirdLessonOf(type) is { } needed ? WasGiven(needed)
            : IsFifthMission && FifthLessonOf(type) is { } last ? WasGiven(last)
            : MonumentPlan.OfType(type) is { } plan ? Asked.Contains(plan.Number)
            : Obelisk.OfType(type) is { } obelisk ? Asked.Contains(obelisk.Number)
            : type == SunTemple.Type ? Asked.Contains(SunTemple.Number)
            : type == Sphinx.Type ? Asked.Contains(Sphinx.Number)
            : Mausoleum.OfType(type) is { } mausoleum ? Asked.Contains(mausoleum.Number)
            : RoyalTomb.OfType(type) is { } tomb ? Asked.Contains(tomb.Number)
            : type == AbuSimbel.Type ? Asked.Contains(AbuSimbel.Number)
            : AlexandrianMonument.OfType(type) is { } alexandrian ? Asked.Contains(alexandrian.Number)
            : type == BuildingCatalog.StonemasonsGuild && Asked.Any(number => RoyalTomb.Numbered(number) != null) ? true
            : type is BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild && Asked.Any(number => number is SunTemple.Number or Sphinx.Number or AbuSimbel.Number || Obelisk.Numbered(number) != null || Mausoleum.Has(number) || AlexandrianMonument.Numbered(number) != null) ? true
            : type is BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild ? Asked.Any(number => MonumentPlan.Numbered(number)?.Guilds.Contains(type) == true)
            : type == BuildingCatalog.CarpentersGuild ? Asked.Any(number => MonumentPlan.Numbered(number) is Pyramid)
            : type == BuildingCatalog.ArtisansGuild ? Asked.Any(number => RoyalTomb.Numbered(number) != null)
            : type == BuildingCatalog.ScribalSchool ? Has(SchoolFlag)
            : BuildingCatalog.IsRaw(type) ? Makes(BuildingCatalog.ResourceOf(type)) && (FlagOf(type) is not { } raw || Has(raw))
            : type == BuildingCatalog.Shipwright ? ShipFlags.Any(Has)
            : type == BuildingCatalog.Brickworks ? MakesBricks
            : type == BuildingCatalog.Zoo && !(CanHave(BuildingCatalog.GameMeat) && HasStraw) ? false
            : type == BuildingCatalog.CattleRanch ? Makes(BuildingCatalog.ResourceOf(type))
            : type == BuildingCatalog.Jeweler && _isBeforeJewelers ? false
            : FlagOf(type) == null && BuildingCatalog.MaterialOf(type) is { } material ? CanHave(material) && (type != BuildingCatalog.LampMaker || CanHave(BuildingCatalog.MaterialOf(BuildingCatalog.Potter)!.Value))
            : IsThirdMission && type == BuildingCatalog.StorageYard ? true
            : type == BuildingCatalog.Roadblock ? !IsSecondMission
            : TempleComplex.Has(type) ? Has(FirstComplexFlag + type - BuildingCatalog.FirstComplex)
            : TempleComplex.IsUpgrade(type) ? true
            : BuildingCatalog.GodOf(type) is { } god ? Knows(god) && (!IsSecondMission || WasGiven(Lesson.Gods))
            : IsSecondMission && WasGiven(Lesson.Entertainment) && type is BuildingCatalog.Booth or BuildingCatalog.JugglerSchool ? true
            : FlagOf(type) is { } flag && (flag == 0 || Has(flag)) && IsOfRank(type);

        /// <summary>Everything, if there is no list of what the city makes.</summary>
        private bool Makes(int resource) => _resources == null || _resources.Made.Contains(resource);

        /// <summary>The city makes it, or some city that trades sells it. Events may change that.</summary>
        private bool CanHave(int resource) => Makes(resource) || _resources!.IsSold(resource);

        /// <summary>There is something to do with the straw that comes with the grain.</summary>
        internal bool UsesStraw => MakesBricks || Allows(BuildingCatalog.CattleRanch) || Allows(BuildingCatalog.Zoo);

        /// <summary>It needs clay, and straw or the grain it comes with. The first missions do without it, even if they have both.</summary>
        private bool MakesBricks => !_isBeforeBrickworks && CanHave(BuildingCatalog.MaterialOf(BuildingCatalog.Brickworks)!.Value) && HasStraw;
        private bool HasStraw => CanHave(BuildingCatalog.Straw) || Makes(BuildingCatalog.ResourceOf(BuildingCatalog.GrainFarm));

        private const int FirstMediumRank = 6, FirstLargeRank = 8;
        private int Rank => Scenario.RankAt + 2 <= _scenario.Length ? BitConverter.ToInt16(_scenario, Scenario.RankAt) : 0;

        /// <summary>The higher the rank of the player, the larger the palaces and mansions.</summary>
        private bool IsOfRank(int type)
        {
            int size = Rank >= FirstLargeRank ? 2 : Rank >= FirstMediumRank ? 1 : 0;
            return BuildingCatalog.IsPalace(type) ? type == BuildingCatalog.FirstPalace + size
                : !BuildingCatalog.IsMansion(type) || type == BuildingCatalog.FirstMansion + size;
        }

        private bool Has(int flag) => FlagsAt + flag * 2 < _scenario.Length && _scenario[FlagsAt + flag * 2] != 0;

        private static Lesson? LessonOf(int type) => type switch
        {
            BuildingCatalog.Firehouse   => Lesson.Fire,
            BuildingCatalog.HuntingLodge or BuildingCatalog.Granary or BuildingCatalog.Bazaar => Lesson.Food,
            BuildingCatalog.WaterSupply => Lesson.Water,
            BuildingCatalog.Architect   => Lesson.Collapse,
            _                           => null,
        };

        private static Lesson? ThirdLessonOf(int type) => type switch
        {
            BuildingCatalog.ClayPit or BuildingCatalog.Potter => Lesson.Industry,
            BuildingCatalog.SmallStatue or BuildingCatalog.MediumStatue or BuildingCatalog.LargeStatue
                or BuildingCatalog.Garden or BuildingCatalog.Plaza or BuildingCatalog.Roadblock => Lesson.Beautification,
            BuildingCatalog.Physician or BuildingCatalog.Apothecary => Lesson.Health,
            _              => null,
        };

        private static Lesson? FifthLessonOf(int type) => type switch
        {
            BuildingCatalog.ReedGatherer or BuildingCatalog.PapyrusMaker or BuildingCatalog.ScribalSchool => Lesson.Education,
            BuildingCatalog.Monument or BuildingCatalog.MediumMonument or BuildingCatalog.BricklayersGuild => Lesson.Monuments,
            _ => null,
        };

        private const int SchoolFlag = 16, FirstComplexFlag = 104;
        // Fishing boats, warships and transports.
        private static readonly int[] ShipFlags = [5, 43, 44];

        // The monuments of the scenario. Not all of them can be built yet.
        private const int MonumentsAt = 1288, MostMonuments = 3;
        private IEnumerable<int> Asked => Enumerable.Range(0, MostMonuments).Select(i => MonumentsAt + i * 2)
            .Select(at => at < _scenario.Length ? _scenario[at] : 0);

        // Zero for what every city has, and null for what is not known yet.
        private static int? FlagOf(int type) => type switch
        {
            BuildingCatalog.Firehouse or BuildingCatalog.Architect or BuildingCatalog.Well or BuildingCatalog.Police => 0,
            BuildingCatalog.GoldMine                         => 2,
            BuildingCatalog.WaterLift   => 3,
            BuildingCatalog.Ditch       => 4,
            BuildingCatalog.FishingWharf => 5,
            BuildingCatalog.WorkCamp    => 6,
            BuildingCatalog.Granary     => 7,
            BuildingCatalog.Bazaar      => 8,
            BuildingCatalog.StorageYard => 9,
            BuildingCatalog.Dock        => 10,
            BuildingCatalog.Booth or BuildingCatalog.JugglerSchool => 11,
            BuildingCatalog.Bandstand or BuildingCatalog.Conservatory => 12,
            BuildingCatalog.Pavilion or BuildingCatalog.DanceSchool => 13,
            BuildingCatalog.SenetHouse  => 14,
            BuildingCatalog.Zoo         => 45,
            BuildingCatalog.FestivalSquare => 15,
            BuildingCatalog.Library     => 17,
            BuildingCatalog.WaterSupply => 18,
            BuildingCatalog.Dentist     => 19,
            BuildingCatalog.Apothecary  => 20,
            BuildingCatalog.Physician   => 21,
            BuildingCatalog.Mortuary    => 22,
            BuildingCatalog.TaxCollector => 23,
            BuildingCatalog.Courthouse  => 24,
            _ when BuildingCatalog.IsPalace(type)  => 25,
            _ when BuildingCatalog.IsMansion(type) => 26,
            BuildingCatalog.SmallStatue or BuildingCatalog.MediumStatue or BuildingCatalog.LargeStatue => 32,
            BuildingCatalog.LowBridge   => 28,
            BuildingCatalog.Ferry       => 29,
            BuildingCatalog.WarshipWharf => 43,
            BuildingCatalog.TransportWharf => 44,
            BuildingCatalog.Garden      => 30,
            BuildingCatalog.Plaza       => 31,
            BuildingCatalog.Wall        => 33,
            BuildingCatalog.Tower       => 34,
            BuildingCatalog.Gatehouse   => 35,
            BuildingCatalog.Recruiter   => 36,
            Forts.Infantry              => 37,
            Forts.Archers               => 38,
            Forts.Charioteers           => 39,
            BuildingCatalog.Academy     => 40,
            BuildingCatalog.Weaponsmith => 41,
            BuildingCatalog.ChariotMaker => 42,
            _                           => null,
        };
    }
}
