using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>Who waits for the boat of a landing, first come, first served.</summary>
    internal readonly struct FerryQueue(byte[] records, int id)
    {
        public const int RecordSize = 224, Count = 50;
        private const int Places = 50, FirstPlace = 20;

        public int Id => id;
        public bool InUse   { get => Get(0) != 0; set => Set(0, value ? 1 : 0); }
        private int First   { get => Get(4); set => Set(4, value); }
        private int End     { get => Get(8); set => Set(8, value); }
        public int Building { get => Get(220); set => Set(220, value); }
        public int Length => (End - First + Places) % Places;

        public void Start(int building)
        {
            records.AsSpan(id * RecordSize, RecordSize).Clear();
            Set(12, Places);
            InUse    = true;
            Building = building;
        }

        public bool Add(int figure)
        {
            if (Length == Places - 1) return false;
            Set(FirstPlace + End * sizeof(int), figure);
            End = (End + 1) % Places;
            return true;
        }

        public int Take()
        {
            int figure = Get(FirstPlace + First * sizeof(int));
            First = (First + 1) % Places;
            return figure;
        }

        public bool Has(int figure)
        {
            for (int i = First; i != End; i = (i + 1) % Places)
                if (Get(FirstPlace + i * sizeof(int)) == figure) return true;
            return false;
        }

        private int Get(int at) => ReadInt32LittleEndian(records.AsSpan(id * RecordSize + at));
        private void Set(int at, int value) => WriteInt32LittleEndian(records.AsSpan(id * RecordSize + at), value);
    }
}
