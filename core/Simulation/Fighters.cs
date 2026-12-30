using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The images of those who fight, and of the archives they come from.</summary>
    internal static class Fighters
    {
        public const int Arrow = FigureType.Arrow, Spear = FigureType.Spear, Sides = 32;
        public const int ForeignArcher = FigureType.ForeignArcher, ForeignInfantryman = FigureType.ForeignInfantryman, ForeignCharioteer = FigureType.ForeignCharioteer;
        public const int EgyptianInfantryman = FigureType.EgyptianInfantryman, EgyptianArcher = FigureType.EgyptianArcher, EgyptianCharioteer = FigureType.EgyptianCharioteer, Bedouin = FigureType.Bedouin;

        // Each walk of 96 images has the 8 of a death next, and then the fight.
        private const int ToDeath = 96, ToFight = 104, ToChariotFight = 108;
        private const int ThiefWalk = 2656, ConstableFight = 1984;
        public const int TombRobberWalk = Others + 1482;

        // Where the images of each archive start, in the numbers of the saved games.
        private const int People = 683, Foreign = 11008, Ambient = 15831, Egyptian = 20105, Others = 20884, Expansion = 23236;

        private static readonly string[] Nations =
            ["Hyksos", "SeaPeople", "Hittite", "Mitani", "Kushite", "Libian", "Nubian", "Canaanite", "Assyrian", "Roman", "Phoenician", "Persian"];
        // The first images of the infantry and the chariots, which are not in the same place for all.
        private static readonly int[] InfantryAt = [297, 257, 297, 297, 257, 257, 257, 257, 297, 297, 257, 297];
        private static readonly int[] ChariotsAt = [599, 534, 567, 599, 559, 559, 527, 559, 599, 575, 535, 567];

        // The ships of each nation: four images of 8 sides sailing, those of sinking, and 8 standing still.
        private static readonly int[] TransportsAt = [497, 433, 465, 497, 457, 457, 425, 457, 497, 473, 433, 465];
        private const int WarshipsNext = 51, EgyptianTransports = 59, ToSinking = 32, ToStill = 43;
        /// <summary>First image of the bubbles over a boat that went down.</summary>
        public const int Bubbles = Ambient + 214;

        private static int ShipOf(int type, int nation) => type switch
        {
            Fleets.EgyptianWarship   => Egyptian,
            Fleets.EgyptianTransport => Egyptian + EgyptianTransports,
            _ => Foreign + TransportsAt[Math.Clamp(nation, 0, Nations.Length - 1)] - 1 + (type == Fleets.Warship ? WarshipsNext - Missing(nation) : 0),
        };

        public static int SinkingOf(int ship, int nation) => ShipOf(ship, nation) + ToSinking;
        public static int StillOf(int ship, int nation)   => ShipOf(ship, nation) + ToStill - (ship == Fleets.Transport ? Missing(nation) : 0);
        /// <summary>The transports of the Sea People have one image less of sinking.</summary>
        private static int Missing(int nation) => nation == 1 ? 1 : 0;

        public static bool IsEnemy(int type) => FigureType.IsEnemy(type);
        public static bool HasChariot(int type) => type is Army.Charioteer or EgyptianCharioteer or ForeignCharioteer;
        public static bool IsMissile(int type) => type is Arrow or Spear;

        /// <summary>First image of the walk, or null for those who do not fight.</summary>
        public static int? WalkOf(int type, int nation) => type switch
        {
            Army.Archer         => 4483,
            Army.Infantryman    => 4683,
            Army.Charioteer     => 4851,
            Sentries.Sentry     => 4075,
            Crime.Thief         => ThiefWalk,
            TombRobbers.Robber  => TombRobberWalk,
            Bedouin             => Ambient + 257,
            EgyptianArcher      => Egyptian + 110,
            EgyptianInfantryman => Egyptian + 406,
            EgyptianCharioteer  => Egyptian + 574,
            ForeignArcher       => Foreign,
            ForeignInfantryman  => Foreign + InfantryAt[Math.Clamp(nation, 0, Nations.Length - 1)] - 1,
            ForeignCharioteer   => Foreign + ChariotsAt[Math.Clamp(nation, 0, Nations.Length - 1)] - 1,
            _ when Fleets.Has(type) => ShipOf(type, nation),
            _                   => null,
        };

        public static int? FightOf(int type, int nation) => type switch
        {
            Crime.Constable => ConstableFight,
            Crime.Thief or TombRobbers.Robber => null,
            EgyptianCharioteer or ForeignCharioteer => WalkOf(type, nation) + ToChariotFight,
            _               => WalkOf(type, nation) + ToFight,
        };

        /// <summary>First image of the death. That of the others is found from the image of their walk.</summary>
        public static int DeathOf(Figure figure, int nation) =>
            Beasts.Has(figure.Type) ? Beasts.DeathOf(figure) : (WalkOf(figure.Type, nation) ?? figure.Image - figure.Facing - Paths.Directions.Length * figure.Frame) + ToDeath;

        /// <summary>The missiles have an image for each of 32 directions.</summary>
        public static int MissileOf(int type) => type == Arrow ? People : Ambient + 2506;

        /// <summary>That of one already in the air, by the way it goes.</summary>
        public static int ImageOfMissile(Figure missile)
        {
            var (x, y) = (missile.FineTarget.X - missile.Fine.X, missile.FineTarget.Y - missile.Fine.Y);
            int side   = (int)Math.Round(Math.Atan2(x, -y) / (2 * Math.PI) * Sides); // from the north, clockwise
            return MissileOf(missile.Type) + (side + Sides) % Sides;
        }

        /// <summary>The archive and the index in it of a number of the saved games.</summary>
        public static (string Archive, int Index) Find(int number, int nation) => number switch
        {
            >= Ambient and < Egyptian  => ("SprAmbient", number - Ambient),
            >= Egyptian and < Others   => ("Egyptian", number - Egyptian),
            >= Others and < Expansion  => ("SprMain2", number - Others),
            >= Foreign and < 11907     => (Nations[Math.Clamp(nation, 0, Nations.Length - 1)], number - Foreign),
            _                          => ("SprMain", number - People),
        };
    }
}
