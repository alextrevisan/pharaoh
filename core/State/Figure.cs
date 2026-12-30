using System;
using Pharaoh.Core.GameData;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.State
{
    /// <summary>What a figure is doing. The numbers mean different things for each type.</summary>
    internal enum FigureAction : byte { Roaming = 1, Returning = 2, Waiting = 8, Arriving = 9, Entering = 10, RoamingOnDuty = 10 }

    /// <summary>A person or animal on the map, read and written directly in its saved game record.</summary>
    internal readonly struct Figure(byte[] records, int id)
    {
        public const int RecordSize = 388;
        public const int Immigrant = FigureType.Immigrant, Emigrant = FigureType.Emigrant, Homeless = FigureType.Homeless, Recruiter = FigureType.Recruiter;

        /// <summary>One map cell, in the fine measure used for walking.</summary>
        public const int CellLength = 15;

        public int Id => id;
        private Span<byte> Record => records.AsSpan(id * RecordSize, RecordSize);

        public bool InUse     => Record[14] != 0;
        public byte Frame     { get => Record[1]; set => Record[1] = value; }
        public int Image      { get => Get(4); set => Set(4, value); }
        /// <summary>The next figure in the same map cell, or zero.</summary>
        public int Next       { get => (ushort)Get(8); set => Set(8, value); }
        /// <summary>How many were in the cell when this one arrived.</summary>
        public int PlaceInCell { set => Set(138, value); }
        public int Type       { get => Record[10]; set => Record[10] = (byte)value; }
        /// <summary>Of a caravan or a ship: the city it comes from and the number of its trader.</summary>
        public byte TradeCity { get => Record[110]; set => Record[110] = value; }
        public byte Trader    { get => Record[127]; set => Record[127] = value; }
        /// <summary>Of a ship: what it took, in loads, how many docks it has been to and for how long the dockers are idle.</summary>
        public byte LoadsTaken { set => Record[111] = value; }
        /// <summary>Counts what the player asked it, to say something else each time.</summary>
        public byte TimesAsked { get => Record[124]; set => Record[124] = value; }
        public byte Tries     { get => Record[122]; set => Record[122] = value; }
        public byte IdleSteps { get => Record[123]; set => Record[123] = value; }
        /// <summary>It goes by water.</summary>
        public bool IsBoat    { set => Record[118] = value ? (byte)1 : (byte)0; }
        /// <summary>The figure that a donkey walks behind.</summary>
        public int Follows    { get => (ushort)Get(104); set => Set(104, value); }
        /// <summary>What it carries, or zero.</summary>
        public byte Resource  { get => Record[11]; set => Record[11] = value; }
        public bool OffRoute  { set => Record[12] = value ? (byte)1 : (byte)0; }
        public byte Direction { get => Record[17]; set => Record[17] = Record[18] = value; }
        /// <summary>The way it looks, also when it stands still.</summary>
        public byte Facing    => Direction < Paths.Directions.Length ? Direction : Record[18];
        /// <summary>It is not going anywhere, and keeps looking the same way.</summary>
        public void Stand() => Record[17] = (byte)Paths.Directions.Length;
        /// <summary>Turns to a cell without walking.</summary>
        public void LookAt((int X, int Y) at)
        {
            int side = Array.IndexOf(Paths.Directions, (Math.Sign(at.X - At.X), Math.Sign(at.Y - At.Y)));
            if (side >= 0) Record[18] = (byte)side;
            Stand();
        }
        /// <summary>It is not walking. Someone who stood when a fight began still counts.</summary>
        public bool IsStanding => Record[17] == Paths.Directions.Length;
        /// <summary>It stands and hits what is in its way.</summary>
        public void Ram(int side) => (Record[17], Record[18]) = (Ramming, (byte)side);
        private const byte Ramming = 11;
        /// <summary>To change it, use <see cref="SavedCity.MoveFigure"/>, which also updates the map.</summary>
        public (int X, int Y) At          { get => GetPair(20); set => SetPair(20, value); }
        public (int X, int Y) Previous    { get => GetPair(24); set => SetPair(24, value); }
        public int Cell                   { get => ReadInt32LittleEndian(Record[32..]); set => WriteInt32LittleEndian(Record[32..], value); }
        public (int X, int Y) Destination { get => GetPair(36); set => SetPair(36, value); }
        public (int X, int Y) Source      { get => GetPair(44); set => SetPair(44, value); }
        public int Wait       { get => Get(54); set => Set(54, value); }
        /// <summary>Of a shoal: how much longer than the shortest is its wait.</summary>
        public byte ExtraWait { get => Record[146]; set => Record[146] = value; }
        /// <summary>Steps that a beast has rested since it last looked for someone to attack.</summary>
        public byte Hunger { get => Record[107]; set => Record[107] = value; }
        public FigureAction Action { get => (FigureAction)Record[56]; set => Record[56] = (byte)value; }
        /// <summary>How far it has walked from the current cell to the next.</summary>
        public byte Progress  { get => Record[57]; set => Record[57] = value; }
        public int Route      { get => Get(58); set => Set(58, value); }
        public int RouteStep  { get => Get(60); set => Set(60, value); }
        public int RouteLength { get => Get(62); set => Set(62, value); }
        public int LongestRoam { get => Get(66); set => Set(66, value); }
        public int RoamLength  { get => Get(68); set => Set(68, value); }
        /// <summary>Has already been to the first road it headed to, and now turns wherever it may.</summary>
        public bool IsWandering { get => Record[70] != 0; set => Record[70] = value ? (byte)1 : (byte)0; }
        public byte CellsRoamed { get => Record[71]; set => Record[71] = value; }
        public sbyte TurnSide   { get => (sbyte)Record[72]; set => Record[72] = (byte)value; }
        public sbyte StepsBeforeTurn { get => (sbyte)Record[73]; set => Record[73] = (byte)value; }
        /// <summary>Position in the fine measure.</summary>
        public (int X, int Y) Fine        { get => GetPair(74); set => SetPair(74, value); }
        public (int X, int Y) FineTarget  { get => GetPair(78); set => SetPair(78, value); }
        /// <summary>What is left to reach <see cref="FineTarget"/>, and the accumulated error of the line to it.</summary>
        public (int X, int Y) FineLeft    { get => GetPair(82); set => SetPair(82, value); }
        public int FineError  { get => Get(86); set => Set(86, value); }
        /// <summary>The building it works for.</summary>
        public int Building   { get => Get(90); set => Set(90, value); }
        /// <summary>The building it goes to, or the animal a hunter is after.</summary>
        public int Target     { get => Get(94); set => Set(94, value); }
        public int Amount     { get => Get(116); set => Set(116, value); }
        /// <summary>For a buyer: the places in the stocks of the four things it goes for, or -1, how much it got of each, and in how many stores it was.</summary>
        public int Wanted(int item)                => Whole(156 + 4 * item);
        public void SetWanted(int item, int slot)  => PutWhole(156 + 4 * item, slot);
        public int Bought(int item)                => Whole(188 + 4 * item);
        public void SetBought(int item, int amount) => PutWhole(188 + 4 * item, amount);
        public bool HasBought => Bought(0) + Bought(1) + Bought(2) + Bought(3) > 0;
        public byte StoresVisited { get => Record[147]; set => Record[147] = value; }
        /// <summary>For a boy: the place in the stocks of what he takes to the bazaar.</summary>
        public byte Carries   { get => Record[122]; set => Record[122] = value; }
        /// <summary>The cart in front of a delivery man, or zero.</summary>
        public int CartImage  { get => Get(384); set => Set(384, value); }
        /// <summary>Where the cart is drawn, in pixels from the figure.</summary>
        public (sbyte X, sbyte Y) CartOffset
        {
            get => ((sbyte)Record[108], (sbyte)Record[109]);
            set => (Record[108], Record[109]) = ((byte)value.X, (byte)value.Y);
        }
        // Fights: what it was doing before, against whom, and the wounds.
        public FigureAction ActionBefore { get => (FigureAction)Record[16]; set => Record[16] = (byte)value; }
        public byte FightSide { get => Record[19]; set => Record[19] = value; }
        public byte Damage    { get => Record[29]; set => Record[29] = value; }
        public byte FightFrame { get => Record[106]; set => Record[106] = value; }
        /// <summary>Steps since an archer last looked for someone to shoot.</summary>
        public byte ShotDelay { get => Record[107]; set => Record[107] = value; }
        public byte Foes      { get => Record[139]; set => Record[139] = value; }
        public int FirstFoe   { get => (ushort)Get(140); set => Set(140, value); }
        public int SecondFoe  { get => (ushort)Get(142); set => Set(142, value); }
        /// <summary>The one it is hitting now.</summary>
        public int Foe        { get => (ushort)Get(144); set => Set(144, value); }
        /// <summary>Of a ferry boat: the number of the list of those who are in it.</summary>
        public int FerryLoad  { get => ReadInt32LittleEndian(Record[284..]); set => WriteInt32LittleEndian(Record[284..], value); }
        /// <summary>Of a boat: how much it can still take, and when it was new.</summary>
        public int Life       { get => ReadInt32LittleEndian(Record[296..]); set => WriteInt32LittleEndian(Record[296..], value); }
        public int MostLife   { get => ReadInt32LittleEndian(Record[300..]); set => WriteInt32LittleEndian(Record[300..], value); }
        /// <summary>Of a ship of the city: how it goes about its order, and the place it guards.</summary>
        public int Mode       { get => Whole(348); set => PutWhole(348, value); }
        public (int X, int Y) GuardedPlace { get => GetPair(332); set => SetPair(332, value); }
        /// <summary>How many cells it went straight on, how many it needs for a full blow, and what the blows take.</summary>
        public int StraightRun { get => Whole(308); set => PutWhole(308, value); }
        public int LongestRun { set => PutWhole(320, value); }
        public int Attack     { get => Whole(336); set => PutWhole(336, value); }
        public int WeakAttack { get => Whole(344); set => PutWhole(344, value); }
        /// <summary>If the crew is fresh, slow or resting, and for how many steps.</summary>
        public byte CrewState { get => Record[340]; set => Record[340] = value; }
        /// <summary>Of a peasant: how many cells of a monument it has worked on without a pause.</summary>
        public byte CellsLeveled { get => Record[340]; set => Record[340] = value; }
        public int CrewSteps  { get => Whole(312); set => PutWhole(312, value); }
        /// <summary>An event called it away.</summary>
        public bool IsForEvent => Get(306) >= 0;
        /// <summary>The number of that event, or -1.</summary>
        public int Event      { get => Get(306); set => Set(306, value); }
        /// <summary>Of a warship: the player wants it to go where the kingdom needs ships.</summary>
        public bool IsChosen  { get => Record[2] != 0; set => Record[2] = value ? (byte)1 : (byte)0; }
        /// <summary>Of an animal: the lodge whose hunters are after it, or zero.</summary>
        public int HuntedBy   { get => Whole(312); set => PutWhole(312, value); }
        private void PutWhole(int at, int value) => WriteInt32LittleEndian(Record[at..], value);
        /// <summary>Of an enemy ship: the month it came, the boat it is after, and how long until it can ram again.</summary>
        public byte MonthHere { get => Record[128]; set => Record[128] = value; }
        public int Prey       { get => (ushort)Get(130); set => Set(130, value); }
        /// <summary>Of a celebrant, in the same place as the wait of a ship.</summary>
        public int TripsLeft  { get => BlowWait; set => BlowWait = value; }
        public int BlowWait   { get => ReadInt32LittleEndian(Record[356..]); set => WriteInt32LittleEndian(Record[356..], value); }
        /// <summary>Of a transport: where its soldiers go, if they are still in it, and how many for which army, which nation, what for and by which event.</summary>
        public (int X, int Y) Landing { get => GetPair(48); set => SetPair(48, value); }
        public bool HasTroops { get => Record[304] != 0; set => Record[304] = value ? (byte)1 : (byte)0; }
        /// <summary>Of a transport of the city: the company it carries or goes for, or zero.</summary>
        public int CompanyAboard { get => Record[146]; set => Record[146] = (byte)value; }
        /// <summary>A soldier in a transport. The files only take it off the map, without calling it hidden.</summary>
        public const FigureAction Aboard = (FigureAction)18;
        public bool IsAboard => Action == Aboard && FigureType.IsSoldier(Type);
        public (int People, int Invasion, int Nation, int AttackKind, int Event) Troops
        {
            get => (Whole(364), Whole(368), Whole(372), Whole(376), Whole(380));
            set
            {
                int at = 364;
                foreach (int each in new[] { value.People, value.Invasion, value.Nation, value.AttackKind, value.Event })
                {
                    WriteInt32LittleEndian(Record[at..], each);
                    at += sizeof(int);
                }
            }
        }
        private int Whole(int at) => ReadInt32LittleEndian(Record[at..]);
        public int Home       { get => Get(92); set => Set(92, value); }
        /// <summary>Of a soldier or a standard: the number of the company, and the place in it, from 0.</summary>
        public int Company    { get => Get(96); set => Set(96, value); }
        public int PlaceInCompany { get => Record[98]; set => Record[98] = (byte)value; }
        /// <summary>Of a soldier: in the fort, or on the way there.</summary>
        public bool IsAtRest  { get => Record[99] != 0; set => Record[99] = value ? (byte)1 : (byte)0; }
        public byte People    { get => Record[100]; set => Record[100] = value; }
        /// <summary>On a bridge the files call it hidden too, and it is drawn after everything else.</summary>
        public bool IsHidden
        {
            get => Record[101] != 0 && Record[119] == 0 || IsAboard;
            set => (Record[101], Record[119]) = value ? ((byte)1, (byte)0) : ((byte)(Record[119] == 0 ? 0 : 1), Record[119]);
        }
        /// <summary>How high over the ground it walks, in pixels.</summary>
        public byte Height    { get => Record[120]; private set => Record[120] = value; }
        private const byte StepsOverBridge = 18;
        /// <summary>It gets into a cell with a bridge this high.</summary>
        public void Climb(byte height) => (Record[119], Record[121]) = (StepsOverBridge, height);
        /// <summary>A step more of the way up or down.</summary>
        public void Rise()
        {
            if (Record[119] == 0)
            {
                if (Height > 0) Height--;
                return;
            }
            Record[101] = --Record[119] == 0 ? (byte)0 : (byte)1;
            if (Record[119] != 0) Height = (byte)(Height + Math.Sign(Record[121] - Height));
        }
        private const byte WallHeight = 18, StepsInside = 24, StepsOnWall = 10;
        /// <summary>It is over a wall, or still behind the parapet of the tower it came out of.</summary>
        public void StandOnWall()
        {
            if (Record[64] > 0) Record[64]--;
            (Record[101], Record[119], Record[120], Record[121]) = (1, Record[64] > 0 ? (byte)0 : StepsOnWall, WallHeight, WallHeight);
        }
        /// <summary>It is in a building, and stays hidden for a while after it leaves.</summary>
        public void GetInside() => (Record[64], Record[101], Record[119]) = (StepsInside, 1, 0);
        public int Sequence   { set => Set(134, value); }

        /// <summary>Of a soldier or an enemy: the one it goes after, or zero.</summary>
        public int Quarry     { get => (ushort)Get(130); private set => Set(130, value); }
        private int Chaser    { set => Set(132, value); } // the last one who went after it, which the original asks for
        public void Chase(Figure quarry)
        {
            Quarry = quarry.Id;
            Set(136, quarry.Get(134));
            quarry.Chaser = Id;
        }
        public void StopChasing() => Quarry = 0;

        /// <summary>Only for <see cref="SavedCity.NewFigure"/>: the loops over the figures do not reach a record that something else puts in use.</summary>
        public void Create()
        {
            Record.Clear();
            Record[13] = Record[14] = Record[15] = 1; // friendly, alive and owned by the player
            Record[152] = 254;
            Set(306, -1);
        }

        /// <summary>It comes with an army, and is not of the city.</summary>
        public void Oppose() => Record[13] = 0;
        public bool IsOpposed => Record[13] == 0;

        public void Delete() => Record.Clear();

        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);
        private (int X, int Y) GetPair(int at) => (Get(at), Get(at + 2));

        private void SetPair(int at, (int X, int Y) value)
        {
            Set(at, value.X);
            Set(at + 2, value.Y);
        }
    }
}
