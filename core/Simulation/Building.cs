using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A city building, read and written directly in its saved game record.</summary>
    internal readonly struct Building(byte[] records, int id)
    {
        public const int RecordSize = 264;
        /// <summary>Type of the first house level, which is also that of the empty plot.</summary>
        public const int FirstHouse = 10, LastHouse = 29;

        public int Id => id;
        private Span<byte> Record => records.AsSpan(id * RecordSize, RecordSize);

        public bool InUse          => Record[0] != 0;
        public byte Size           { get => Record[3]; set => Record[3] = value; }
        public bool IsMerged       { get => Record[4] != 0; set => Record[4] = value ? (byte)1 : (byte)0; }
        public byte HouseSize      { set => Record[5] = value; }
        public int X               { get => Get(6); set => Set(6, value); }
        public int Y               { get => Get(8); set => Set(8, value); }
        public int Cell            { set => WriteInt32LittleEndian(Record[12..], value); }
        public int Type            { get => Get(16); set => Set(16, value); }
        public int Sequence        { set => Set(22, value); }
        public int Population      { get => Get(28); set => Set(28, value); }
        public int Room            { get => Get(30); set => Set(30, value); }
        /// <summary>Distance from the city entrance to the house's road. Zero if it has no road.</summary>
        public int EntryDistance   { get => Get(32); set => Set(32, value); }
        public int HighestPopulation { get => Get(34); set => Set(34, value); }
        public int DaysWithoutRoad { get => Get(36); set => Set(36, value); }
        /// <summary>Who is on the way to the house, or zero.</summary>
        public int Immigrant       { get => Get(46); set => Set(46, value); }
        /// <summary>Number of the house, from 0 to 127, which spreads out in time what happens to it.</summary>
        public byte Delay          { get => Record[77]; set => Record[77] = value; }

        public bool IsHouse => InUse && Type is >= FirstHouse and <= LastHouse;

        public void Create()
        {
            Record.Clear();
            Record[0] = Record[1] = 1; // in use, and owned by the player
            Record[66] = 255;
            // Values the original gives every new plot.
            Set(194, 70);
            Set(228, 25);
            Set(244, 29);
            Set(248, 46);
        }

        public void Delete() => Record.Clear();

        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);
    }
}
