namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What the first missions teach step by step. Each lesson unlocks buildings. Gods and entertainment are of the
    /// second one, industry and beautification of the third. The numbers are their places in the saved game.
    /// </summary>
    public enum Lesson { Fire, Food, Water, Collapse, Gods, Entertainment, Industry = 7, Beautification = 9 }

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

        // In the scenario, what each god is to the city. Zero for the unknown ones.
        private const int GodsAt = 10;

        private readonly byte[] _scenario, _lessons;
        private readonly byte[]? _details;

        internal Permissions(byte[] scenario, byte[] lessons, int mission = 0, byte[]? details = null) =>
            (_scenario, _lessons, _details, IsSecondMission, IsThirdMission) = (scenario, lessons, details, mission == 1, mission == 2);

        public bool IsSecondMission { get; }
        public bool IsThirdMission { get; }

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
                         _                    => [],
                     })
                if (_details is { } details && detail < details.Length) details[detail] = 1;
        }

        /// <summary>Whether the lesson is one that this mission has yet to give.</summary>
        internal bool WillGive(Lesson lesson) => !WasGiven(lesson)
            && lesson switch
            {
                Lesson.Gods or Lesson.Entertainment      => IsSecondMission,
                Lesson.Industry or Lesson.Beautification => IsThirdMission,
                _                                        => IsFirstMission,
            };

        /// <summary>From 0: Osiris, Ra, Ptah, Seth and Bast.</summary>
        private bool Knows(int god) => _scenario[GodsAt + god * 2] != 0;

        /// <summary>The building is allowed, or will be once the lesson about it comes.</summary>
        internal bool WillAllow(int type) => Allows(type) || IsThirdMission && ThirdLessonOf(type) != null
            || IsFirstMission && LessonOf(type) != null;

        public bool Allows(int type) => IsFirstMission ? LessonOf(type) is { } lesson && WasGiven(lesson) || type == BuildingCatalog.Well
            : IsThirdMission && ThirdLessonOf(type) is { } needed ? WasGiven(needed)
            : IsThirdMission && type is BuildingCatalog.FigFarm or BuildingCatalog.StorageYard ? IsThirdMission
            : IsThirdMission && type == BuildingCatalog.HuntingLodge ? false
            : BuildingCatalog.GodOf(type) is { } god ? Knows(god) && (!IsSecondMission || WasGiven(Lesson.Gods))
            : IsSecondMission && WasGiven(Lesson.Entertainment) && type is BuildingCatalog.Booth or BuildingCatalog.JugglerSchool ? true
            : FlagOf(type) is { } flag && (flag == 0 || Has(flag));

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
            41 or 42 or 43 => Lesson.Beautification,
            _              => null,
        };

        // Zero for what every city has, and null for what is not known yet.
        private static int? FlagOf(int type) => type switch
        {
            BuildingCatalog.Firehouse or BuildingCatalog.Architect or BuildingCatalog.Well or BuildingCatalog.HuntingLodge
                or BuildingCatalog.Police => 0,
            BuildingCatalog.GoldMine                         => 2,
            BuildingCatalog.WorkCamp    => 6,
            BuildingCatalog.Granary     => 7,
            BuildingCatalog.Bazaar      => 8,
            BuildingCatalog.Booth or BuildingCatalog.JugglerSchool => 11,
            34                          => 12,
            35                          => 13,
            32                          => 14,
            51                          => 16,
            53                          => 17,
            BuildingCatalog.WaterSupply => 18,
            49                          => 19,
            46                          => 20,
            206                         => 21,
            47                          => 22,
            86                          => 23,
            184                         => 24,
            187                         => 25,
            41 or 42 or 43              => 32,
            95                          => 36,
            94                          => 40,
            112                         => 41,
            205                         => 42,
            _                           => null,
        };
    }
}
