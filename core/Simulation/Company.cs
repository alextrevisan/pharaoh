using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The soldiers of a fort, read and written directly in their saved game record.</summary>
    internal readonly struct Company(byte[] records, int id)
    {
        public const int RecordSize = 144, Most = 16;

        private const int FirstSoldier = 8;

        /// <summary>From 1.</summary>
        public int Id => id;
        private Span<byte> Record => records.AsSpan(id * RecordSize, RecordSize);

        public bool InUse     => Record[0] != 0;
        /// <summary>It is of the city, and not of an enemy or a herd of animals.</summary>
        public bool IsOurs    => InUse && Record[66] != 0;
        /// <summary>Line of its name in the section of texts about companies.</summary>
        public int Name       => Record[2];
        /// <summary>All its soldiers are in the fort.</summary>
        public bool IsHome    { get => Record[3] != 0; set => Record[3] = value ? (byte)1 : (byte)0; }
        /// <summary>Type of figure of its soldiers.</summary>
        public int SoldierType => Get(4);
        public int Fort       => Get(6);
        public int Count      { get => Record[40]; private set => Record[40] = (byte)value; }
        /// <summary>The north corner of the ground where it rests.</summary>
        public (int X, int Y) Home => (Get(54), Get(56));
        /// <summary>The figure of its standard, or zero.</summary>
        public int Standard   { get => Get(64); set => Set(64, value); }
        /// <summary>The kind of soldier it is asking for, or zero.</summary>
        public Recruit Wanted { get => (Recruit)Get(70); set => Set(70, (int)value); }
        /// <summary>From 0 to 100.</summary>
        public int Experience { get => Get(122); set => Set(122, value); }

        /// <summary>From 0 to 100.</summary>
        public int Morale     => Get(44);
        /// <summary>Seth keeps new soldiers away.</summary>
        public bool IsCursed  => Get(100) != 0;
        /// <summary>Its standard does not wave.</summary>
        public bool IsStill   { get => Get(90) != 0; set => Set(90, value ? 1 : 0); }

        public void Create(int name, int type, int fort, (int X, int Y) home)
        {
            Record.Clear();
            Record[0] = Record[1] = Record[3] = Record[66] = 1;
            Record[2]  = (byte)name;
            Record[41] = Most;
            Set(4, type);
            Set(6, fort);
            Set(42, 1); // two rows
            Set(44, 50); // morale
            foreach (int place in new[] { 46, 50, 54 }) // where it goes, where it stands and where it rests
            {
                Set(place, home.X);
                Set(place + 2, home.Y);
            }
            Set(130, -1);
            Set(140, -1);
            Set(142, -1);
        }

        public void Delete() => Record.Clear();

        /// <summary>Forgets who the soldiers are, to count them again.</summary>
        public void Dismiss()
        {
            Record.Slice(FirstSoldier, Most * 2).Clear();
            Count = 0;
            IsHome = true;
            Set(74, 0);
            Set(76, 0);
        }

        /// <summary>Gives the soldier the next place in the company.</summary>
        public void Enlist(Figure soldier, int strength)
        {
            if (Count >= Most) return;
            soldier.PlaceInCompany = Count;
            Set(FirstSoldier + 2 * Count, soldier.Id);
            Count++;
            Set(74, Get(74) + soldier.Damage);
            Set(76, Get(76) + strength);
            if (!soldier.IsAtRest) IsHome = false;
        }

        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);
    }

    /// <summary>What a company asks the recruiter for. The higher, the sooner it is answered.</summary>
    internal enum Recruit { None, Archer, Infantryman, Charioteer }
}
