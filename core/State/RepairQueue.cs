using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>The ships that wait for a shipwright to repair them, first come, first served.</summary>
    internal readonly struct RepairQueue(byte[] records, int id)
    {
        public const int RecordSize = 820, Count = 10;
        private const int Places = 20, CapacityAt = 4, FirstAt = 8, LastAt = 12, InUseAt = 16, FirstPlace = 20;

        public int Length   { get => Get(0); private set => Set(0, value); }
        private int Capacity => Math.Max(1, Get(CapacityAt));

        /// <summary>The last one is just before the first while it is empty.</summary>
        public void Start()
        {
            records.AsSpan(id * RecordSize, RecordSize).Clear();
            Set(CapacityAt, Places);
            Set(FirstAt, 1);
            records[id * RecordSize + InUseAt] = 1;
        }

        /// <summary>False if there is no place for another ship.</summary>
        public bool Add(int ship)
        {
            if (Length >= Capacity) return false;
            Set(LastAt, (Get(LastAt) + 1) % Capacity);
            Set(FirstPlace + Get(LastAt) * sizeof(int), ship);
            Length++;
            return true;
        }

        public int Take()
        {
            int first = Get(FirstAt);
            Set(FirstAt, (first + 1) % Capacity);
            Length--;
            return Get(FirstPlace + first * sizeof(int));
        }

        public void Remove(int ship)
        {
            for (int left = Length; left > 0; left--)
                if (Take() is var each && each != ship) Add(each);
        }

        private int Get(int at) => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + at));
        private void Set(int at, int value) => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + at), value);
    }
}
