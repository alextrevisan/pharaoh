using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>The types of figures, with the numbers of the saved games.</summary>
    internal static class FigureType
    {
        // Of the city.
        public const int Immigrant = 1, Emigrant = 2, Homeless = 3;
        public const int DeliveryMan = 4, Recruiter = 5, TaxCollector = 7, Architect = 8, YardMan = 9, Marshal = 10, Docker = 38;
        public const int Archer = 11, Infantryman = 12, Charioteer = 13, Standard = 14, Sentry = 42, Constable = 88;
        public const int Juggler = 15, Musician = 16, Dancer = 17, SenetPlayer = 18, Celebrant = 91, Zookeeper = 105;
        public const int Protester = 22, Thief = 23, TombRobber = 24, Plagued = 98;
        public const int BazaarTrader = 26, BazaarBuyer = 39, BazaarBoy = 66;
        public const int Priest = 27, Teacher = 29, Librarian = 30, Dentist = 31, Physician = 32, Herbalist = 33, Embalmer = 34, Scribe = 40, WaterCarrier = 87, Magistrate = 89;
        public const int Hunter = 73, TreeCutter = 75, ReedCutter = 90, Peasant = 85;
        public const int Carpenter = 79, Bricklayer = 80, Stonemason = 81, Artisan = 108, Sled = 86, Puller = 96;

        // Traders and boats.
        public const int CaravanLeader = 19, Donkey = 21, TradeShip = 20;
        public const int FishingBoat = 25, FerryBoat = 76, Transport = 77, Warship = 78;

        // Animals. The mark shows where a shoal is, and is never seen.
        public const int Birds = 68, Ostrich = 69, Antelope = 70;
        public const int Crocodile = 82, Hyena = 83, Hippopotamus = 84, Asp = 102, Lion = 103, Scorpion = 104;
        public const int ShoalMark = 65, Shoal = 95;

        // Of other armies.
        public const int ForeignArcher = 43, ForeignInfantryman = 44, ForeignCharioteer = 45;
        public const int EgyptianInfantryman = 54, EgyptianArcher = 55, EgyptianCharioteer = 56, Bedouin = 99;
        public const int EnemyTransport = 92, EnemyWarship = 93, EgyptianWarship = 100, EgyptianTransport = 101;
        // The end of the range of those who come by land. The game has no name for it.
        private const int LastForeigner = 57;

        // The game has names for these, but nothing here makes one.
        public const int Worker = 35, Native = 41, Ballista = 62, Missionary = 64, FuneralWalker = 94, Frog = 106;

        // What is shot.
        public const int Arrow = 60, Spear = 71, HunterSpear = 74;

        /// <summary>A soldier of the city.</summary>
        public static bool IsSoldier(int type) => type is Archer or Infantryman or Charioteer;
        /// <summary>Someone of an army that attacks the city, on land.</summary>
        public static bool IsEnemy(int type) => type is >= ForeignArcher and <= LastForeigner or Bedouin;

        // Those who know where they are going, and those who move in or out.
        private static readonly int[] Passengers =
        [
            DeliveryMan, YardMan, Archer, Infantryman, Charioteer, Juggler, Musician, Dancer, SenetPlayer, CaravanLeader, Docker, BazaarBuyer, Sentry, Hunter, TreeCutter, Carpenter, Bricklayer, Stonemason,
            Peasant, ReedCutter, Zookeeper, Artisan,
        ];
        private static readonly int[] Migrants = [Immigrant, Emigrant, Homeless, FuneralWalker];

        public static Crossing CrossingOf(int type) => Migrants.Contains(type) ? Crossing.OwnBoat : Passengers.Contains(type) ? Crossing.Ferry : Crossing.None;
    }
}
