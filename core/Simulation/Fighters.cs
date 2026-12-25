using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The images of those who fight, and of the archives they come from.</summary>
    internal static class Fighters
    {
        public const int Arrow = 60, Spear = 71;
        public const int ForeignArcher = 43, ForeignInfantryman = 44, ForeignCharioteer = 45;
        public const int EgyptianInfantryman = 54, EgyptianArcher = 55, EgyptianCharioteer = 56, Bedouin = 99;

        // Each walk of 96 images has the 8 of a death next, and then the fight.
        private const int ToDeath = 96, ToFight = 104, ToChariotFight = 108;
        private const int ThiefWalk = 2656, ConstableFight = 1984;

        // Where the images of each archive start, in the numbers of the saved games.
        private const int People = 683, Foreign = 11008, Ambient = 15769, Egyptian = 20043, Others = 20822;

        private static readonly string[] Nations =
            ["Hyksos", "SeaPeople", "Hittite", "Mitani", "Kushite", "Libian", "Nubian", "Canaanite", "Assyrian", "Roman", "Phoenician", "Persian"];
        // The first images of the infantry and the chariots, which are not in the same place for all.
        private static readonly int[] InfantryAt = [297, 257, 297, 297, 257, 257, 257, 257, 297, 297, 257, 297];
        private static readonly int[] ChariotsAt = [599, 534, 567, 599, 559, 559, 527, 559, 599, 575, 535, 567];

        public static bool IsEnemy(int type) => type is >= ForeignArcher and <= 57 or Bedouin;
        public static bool HasChariot(int type) => type is Army.Charioteer or EgyptianCharioteer or ForeignCharioteer;
        public static bool IsMissile(int type) => type is Arrow or Spear;

        /// <summary>First image of the walk, or null for those who do not fight.</summary>
        public static int? WalkOf(int type, int nation) => type switch
        {
            Army.Archer         => 4483,
            Army.Infantryman    => 4683,
            Army.Charioteer     => 4851,
            Crime.Thief         => ThiefWalk,
            Bedouin             => Ambient + 257,
            EgyptianArcher      => Egyptian + 110,
            EgyptianInfantryman => Egyptian + 406,
            EgyptianCharioteer  => Egyptian + 574,
            ForeignArcher       => Foreign,
            ForeignInfantryman  => Foreign + InfantryAt[Math.Clamp(nation, 0, Nations.Length - 1)] - 1,
            ForeignCharioteer   => Foreign + ChariotsAt[Math.Clamp(nation, 0, Nations.Length - 1)] - 1,
            _                   => null,
        };

        public static int? FightOf(int type, int nation) => type switch
        {
            Crime.Constable => ConstableFight,
            Crime.Thief     => null,
            EgyptianCharioteer or ForeignCharioteer => WalkOf(type, nation) + ToChariotFight,
            _               => WalkOf(type, nation) + ToFight,
        };

        /// <summary>First image of the death. That of the others is found from the image of their walk.</summary>
        public static int DeathOf(Figure figure, int nation) =>
            (WalkOf(figure.Type, nation) ?? figure.Image - figure.Facing - Paths.Directions.Length * figure.Frame) + ToDeath;

        /// <summary>The missiles have an image for each of 32 directions.</summary>
        public static int MissileOf(int type) => type == Arrow ? People : Ambient + 2506;

        /// <summary>The archive and the index in it of a number of the saved games.</summary>
        public static (string Archive, int Index) Find(int number, int nation) => number switch
        {
            >= Ambient and < Egyptian  => ("SprAmbient", number - Ambient),
            >= Egyptian and < Others   => ("Egyptian", number - Egyptian),
            >= Foreign and < 11907     => (Nations[Math.Clamp(nation, 0, Nations.Length - 1)], number - Foreign),
            _                          => ("SprMain", number - People),
        };
    }
}
