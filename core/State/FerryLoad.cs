using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>Who is in the boat.</summary>
    internal readonly struct FerryLoad(byte[] records, int id)
    {
        public const int Chunk = 138;
        public const int RecordSize = 44, Count = 50, Seats = 4;
        private const int Places = 10, Nobody = -1;

        public int Id => id;
        public bool InUse { get => records[id * RecordSize] != 0; set => records[id * RecordSize] = value ? (byte)1 : (byte)0; }

        public int this[int seat]
        {
            get => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + 4 + seat * sizeof(int)));
            set => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + 4 + seat * sizeof(int)), value);
        }

        public void Empty()
        {
            for (int seat = 0; seat < Places; seat++) this[seat] = Nobody;
        }

        public bool Has(int figure)
        {
            for (int seat = 0; seat < Seats; seat++)
                if (this[seat] == figure) return true;
            return false;
        }
    }
}
