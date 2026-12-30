using System;
using Pharaoh.Core.State;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The soldiers of a fort, read and written directly in their saved game record.</summary>
    internal readonly struct Company(byte[] records, int id)
    {
        public const int RecordSize = 144, Most = 16;
        /// <summary>The records before this one are for the forts.</summary>
        public const int FirstEnemy = 10;

        private const int SoldiersAt = 8;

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
        /// <summary>The one that leads it, or zero.</summary>
        public int FirstSoldier => Get(SoldiersAt);
        public int Count      { get => Record[40]; private set => Record[40] = (byte)value; }
        /// <summary>The north corner of the ground where it rests.</summary>
        public (int X, int Y) Home => (Get(54), Get(56));
        /// <summary>The figure of its standard, or zero.</summary>
        public int Standard   { get => Get(64); set => Set(64, value); }
        /// <summary>The kind of soldier it is asking for, or zero.</summary>
        public Recruit Wanted { get => (Recruit)Get(70); set => Set(70, (int)value); }
        /// <summary>From 0 to 100.</summary>
        public int Experience { get => Get(122); set => Set(122, value); }

        public Formation Formation { get => (Formation)Get(42); set => Set(42, (int)value); }
        /// <summary>It charged, and its horses rest before they can do it again.</summary>
        public bool IsWinded  { get => Get(126) != 0; set => (_, _) = (Set(126, value ? 1 : 0), Set(128, 0)); }
        /// <summary>How long they have rested.</summary>
        public int Rest       { get => Get(128); set => Set(128, value); }
        /// <summary>From 0 to the most it may have.</summary>
        public int Morale     { get => Get(44); set => Set(44, Math.Clamp(value, 0, MostMorale)); }
        /// <summary>The way it advanced, or shot, the last time. A line is strong against who comes from there.</summary>
        public int Front      { get => Record[107]; set => Record[107] = (byte)value; }
        /// <summary>Where it was when its front was last found.</summary>
        public (int X, int Y) Before { get => (Get(108), Get(110)); set => (_, _) = (Set(108, value.X), Set(110, value.Y)); }
        /// <summary>Some of its soldiers learned in an academy, and it keeps a higher morale.</summary>
        public bool IsTaught  { get => Get(72) != 0; set => Set(72, value ? 1 : 0); }
        /// <summary>The way it faces when it arrives.</summary>
        public int Side       { get => Record[113]; set => Record[113] = (byte)value; }
        /// <summary>Where it stands now.</summary>
        public (int X, int Y) Post { get => (Get(46), Get(48)); set => (_, _) = (Set(46, value.X), Set(48, value.Y)); }
        /// <summary>Where it was told to go.</summary>
        public (int X, int Y) Goal { get => (Get(50), Get(52)); set => (_, _) = (Set(50, value.X), Set(52, value.Y)); }

        // How long it holds back after a fight, after shooting and after being shot at, and by whom.
        public int FightHalt    { get => Get(80); set => Set(80, value); }
        public int MissileHalt  { get => Get(92); set => Set(92, value); }
        public int MissileAlert { get => Get(94); set => Set(94, value); }
        public int ShotBy       { get => Get(96); set => Set(96, value); }

        /// <summary>The player wants it to go where the kingdom needs troops.</summary>
        public bool IsChosen    { get => Record[103] != 0; set => Record[103] = value ? (byte)1 : (byte)0; }
        /// <summary>The number of the event that took it away from the city, or -1.</summary>
        public int Battle       { get => Get(130); set => Set(130, value); }
        public bool IsAway      => Battle >= 0;
        /// <summary>The figure of the transport it is in, or zero.</summary>
        public int Ship         { get => ReadInt32LittleEndian(Record[132..]); set => WriteInt32LittleEndian(Record[132..], value); }
        /// <summary>What it is worth in a battle far away.</summary>
        public int Strength     => Count * ((SoldierType == FigureType.Charioteer ? 200 : 100) + Experience) / 100;

        // Of an enemy.
        /// <summary>It came with an invasion, and it is not a herd.</summary>
        public bool IsArmy      => InUse && (IsOurs || Invasion != 0);
        public int Age          { get => Get(78); set => Set(78, value); }
        /// <summary>For how many more commands it marches, gets together around the first company, and stands.</summary>
        public int March        { get => Get(82); set => Set(82, value); }
        public int Gathering    { get => Get(84); set => Set(84, value); }
        public int Halt         { get => Get(86); set => Set(86, value); }
        public int TargetBuilding { get => Get(62); set => Set(62, value); }
        public int AttackKind   { get => Get(68); set => Set(68, value); }
        /// <summary>The number of the event that brought it.</summary>
        public int Event        { get => Get(120); set => Set(120, value); }
        /// <summary>The same for all the companies that came together.</summary>
        public int Invasion     { get => Get(136); set => Set(136, value); }
        /// <summary>Its place among those that came together, from 0.</summary>
        public int Wave         { get => Record[88]; set => Record[88] = (byte)value; }
        /// <summary>Times it found nothing to attack. After many, it leaves.</summary>
        public int Lost         { get => Record[104]; set => Record[104] = (byte)value; }
        public bool IsFleeing   { get => Record[102] != 0; set => Record[102] = value ? (byte)1 : (byte)0; }

        private int MostMorale => IsOurs ? (SoldierType == FigureType.Charioteer ? 80 : 60) + (IsTaught ? 20 : 0)
            : SoldierType == FigureType.Bedouin ? 80 : FigureType.IsEnemy(SoldierType) ? 70 : 100;

        /// <summary>A company of an army that attacks the city.</summary>
        public void Attack(int type, (int X, int Y) from, int side, int attackKind, int number, int invasion, int wave)
        {
            Record.Clear();
            Record[0] = 1;
            Record[2]  = (byte)(id - FirstEnemy);
            Record[41] = Most;
            Set(4, type);
            Set(44, 100);
            Formation = type == FigureType.Bedouin ? Formation.Horde : side % 4 == 0 ? Formation.Column : Formation.Row;
            Side      = side;
            Set(54, from.X);
            Set(56, from.Y);
            (Post, Goal)  = (from, from);
            (AttackKind, Event, Invasion, Wave) = (attackKind, number, invasion, wave);
        }
        // Of a herd of animals.
        public bool IsHerd      => InUse && Record[105] != 0;
        /// <summary>They attack people, and are not game for the hunters.</summary>
        public bool IsOfBeasts  => Record[105] == 1;
        /// <summary>The animals go around it.</summary>
        public (int X, int Y) Place { get => (Get(58), Get(60)); set => (_, _) = (Set(58, value.X), Set(60, value.Y)); }
        /// <summary>Turns since the last beast was born.</summary>
        public int Births       { get => Record[117]; set => Record[117] = (byte)value; }
        /// <summary>Turns since it last went to another place.</summary>
        public int Idleness     { get => Get(84); set => Set(84, value); }

        public void CreateHerd(int type, (int X, int Y) place, int size, bool isOfBeasts)
        {
            Record.Clear();
            Record[0]   = 1;
            Record[2]   = (byte)(id - FirstEnemy);
            Record[41]  = (byte)size;
            Record[105] = isOfBeasts ? (byte)1 : (byte)2;
            Set(4, type);
            Set(42, 9);
            Set(44, 100);
            Set(54, place.X);
            Set(56, place.Y);
            Set(78, 24);
            Place = place;
        }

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

        /// <summary>From 0 to 100, for all its soldiers together.</summary>
        public int Health => Get(76) <= 0 ? 0 : 100 - Math.Min(100, Get(74) * 100 / Get(76));

        /// <summary>Forgets who the soldiers are, to count them again.</summary>
        public void Dismiss()
        {
            Record.Slice(SoldiersAt, Most * 2).Clear();
            Count = 0;
            IsHome = true;
            Set(74, 0);
            Set(76, 0);
        }

        /// <summary>Gives the soldier the next place in the company.</summary>
        public void Enlist(Figure soldier, int strength)
        {
            soldier.PlaceInCompany = Count % Most;
            if (Count < Most) Set(SoldiersAt + 2 * Count, soldier.Id); // a company of an enemy may have more
            Count++;
            Set(74, Get(74) + soldier.Damage);
            Set(76, Get(76) + strength);
            if (!soldier.IsAtRest) IsHome = false;
        }

        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private int Set(int at, int value)
        {
            WriteInt16LittleEndian(Record[at..], (short)value);
            return value;
        }
    }

    /// <summary>How a company stands, with the numbers that the original saves.</summary>
    public enum Formation { Charge, Column, Row, LooseRow, LooseColumn, MopUp = 6, Horde = 8, Nearby = 15 }

    /// <summary>What a company asks the recruiter for. The higher, the sooner it is answered.</summary>
    internal enum Recruit { None, Archer, Infantryman, Charioteer }
}
