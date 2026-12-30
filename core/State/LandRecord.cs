using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>What the land of each cell is like, and the river that floods some of it.</summary>
    public sealed class LandRecord
    {
        internal const int Fertility = 135, Quality = 170;
        private const int Growth = 144, Ruins = 168, RiverChunk = 147;

        private readonly CityMap _map;
        private readonly byte[] _fertility, _quality, _growth, _ruins, _river;

        internal LandRecord(SaveFile file, CityMap map)
        {
            _map = map;
            (_fertility, _quality, _growth, _ruins, _river) = (file[Fertility], file[Quality], file[Growth], file[Ruins], file[RiverChunk]);
        }

        /// <summary>From 0 to 100.</summary>
        public int FertilityAt(int x, int y) => _fertility[_map.GridCell(x, y)];
        internal void SetFertility(int x, int y, int value) => _fertility[_map.GridCell(x, y)] = (byte)value;

        /// <summary>How good the ground is for the trees and the grass, which is not the fertility of the floodplain.</summary>
        internal byte QualityAt(int x, int y) => _quality[_map.GridCell(x, y)];

        /// <summary>How much the reeds or the tree of a cell have grown, up to 255.</summary>
        internal byte GrowthAt(int x, int y) => _growth[_map.GridCell(x, y)];
        internal void SetGrowth(int x, int y, byte value) => _growth[_map.GridCell(x, y)] = value;

        /// <summary>The type of the building whose rubble is in a cell.</summary>
        internal int RuinAt(int x, int y) => _ruins[_map.GridCell(x, y)];
        internal void SetRuin(int x, int y, int type) => _ruins[_map.GridCell(x, y)] = (byte)type;

        internal int River(River fact) => _river.Int((int)fact * 4);
        internal void SetRiver(River fact, int value) => _river.SetInt((int)fact * 4, value);
    }

    /// <summary>What the city knows about the river, by its place in the saved game. The season is in 392nds of a year.</summary>
    internal enum River { Season = 0, Duration = 1, Usual = 2, Next = 5, NextCopy = 7, Current = 8 }
}
