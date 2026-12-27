using System;
using System.Collections.Generic;
using System.Linq;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.GameData
{
    public enum EventKind : byte
    {
        None, Request, Invasion, Earthquake, SeaTradeProblem = 6, LandTradeProblem, WagesRise, WagesFall, BadWater, MineCollapse, ClayPitFlood,
        DemandRises, DemandFalls, PriceRises, PriceFalls, KingdomRises, KingdomFalls, CityStatus, Message, FailedFlood, PerfectFlood, Gift,
        CrimeWave = 28,
    }

    /// <summary>When an event happens. The copies are of events that only happen because of others.</summary>
    [Flags]
    public enum EventTrigger { Once, OnlyByEvent, Recurring, Spent = 4, RequestCopy = 8, Copy = 12, KingdomFavor = 16 }

    /// <summary>What the messages that change nothing are about.</summary>
    public enum MessageKind { CitySaved, BattleWon, BattleLost, Acknowledgement }

    public enum CityChange { Falls, Conquered, NewRoute, LostRoute, Siege }

    public enum RequestKind { General, CityUnderAttack, DistantBattle, Festival, Project, Famine, Threat }

    /// <summary>The numbers that the original saves.</summary>
    public enum EventState : byte { New, Asked, Overdue, Failed = 5, Received = 6, Sent = 8, SentLate = 9 }

    /// <summary>What happens with a request for troops, with the numbers that the original saves.</summary>
    public enum TroopState : byte { Waiting, Away = 5, Winners, Latecomers, Over }

    /// <summary>One of the events of the scenario, read and written directly in its saved game record.</summary>
    public readonly struct ScenarioEvent(byte[] records, int number)
    {
        internal const int Size = 124, First = 4, Most = 150;
        private const int NumberAt = 0, MonthAt = 3, ItemAt = 4, AmountAt = 12, YearAt = 20, RouteAt = 28, CompletedAt = 36, RefusedAt = 38,
            TriggerAt = 40, MonthsAt = 44, MonthsLeftAt = 46, StateAt = 48, OverdueAt = 49, ActiveAt = 50, ToldReadyAt = 51, ParentAt = 52,
            TooLateAt = 82, DefeatAt = 84, FromPharaohAt = 86, PathAt = 88, SubtypeAt = 96, ReasonsAt = 106,
            WarshipsAt = 54, AttackAt = 56, NoticesAt = 87, ReminderAt = 97;

        private Span<byte> Record => records.AsSpan(First + number * Size, Size);

        public int Number     => number;
        public EventKind Kind => (EventKind)Record[2];
        public int Item       => Get(ItemAt);
        public int Amount     => Get(AmountAt);
        /// <summary>The trade route of the city it is about, or -1.</summary>
        public int Route      => Get(RouteAt);
        /// <summary>Months to answer a request.</summary>
        public int Months     => Get(MonthsAt);
        public bool IsFromPharaoh => Record[FromPharaohAt] != 0;
        public CityChange Change  => (CityChange)Record[SubtypeAt];
        public MessageKind Message => (MessageKind)Record[SubtypeAt];
        public RequestKind Request => (RequestKind)Record[SubtypeAt];

        /// <summary>Warships that come with an army by the river.</summary>
        internal int Warships      => Record[WarshipsAt];
        /// <summary>The army comes by the river.</summary>
        internal bool IsByRiver    => Route is >= FirstRiverRoute and <= LastRiverRoute;
        internal const int FirstRiverRoute = 9, LastRiverRoute = 16;

        /// <summary>What an army goes for.</summary>
        internal int AttackKind    => Get(AttackAt);
        /// <summary>The army was already announced so many months ahead, a bit for each notice.</summary>
        internal int Notices       { get => Record[NoticesAt]; set => Record[NoticesAt] = (byte)value; }

        public int OnCompleted => Get(CompletedAt);
        public int OnRefused   => Get(RefusedAt);
        public int OnTooLate   => Get(TooLateAt);
        public int OnDefeat    => Get(DefeatAt);

        public EventTrigger Trigger
        {
            get => (EventTrigger)ReadInt32LittleEndian(Record[TriggerAt..]);
            internal set => WriteInt32LittleEndian(Record[TriggerAt..], (int)value);
        }

        /// <summary>Years since the scenario began. In those that only happen because of others, months after them.</summary>
        public int Year  { get => Get(YearAt); internal set => Set(YearAt, value); }
        /// <summary>From 0 to 11.</summary>
        public int Month { get => Record[MonthAt]; internal set => Record[MonthAt] = (byte)value; }

        public int MonthsLeft       { get => Get(MonthsLeftAt);            internal set => Set(MonthsLeftAt, value); }
        /// <summary>For gifts, one of <see cref="GiftState"/>.</summary>
        public EventState State     { get => (EventState)Record[StateAt];  internal set => Record[StateAt] = (byte)value; }
        /// <summary>Asks for soldiers, and not for goods.</summary>
        public bool IsForTroops     => Kind == EventKind.Request && (Item == EventItems.Troops || Request is RequestKind.CityUnderAttack or RequestKind.DistantBattle);
        /// <summary>Asks for goods or money that may still be sent.</summary>
        public bool IsWaiting       => Kind == EventKind.Request && IsActive && State <= EventState.Overdue && !IsForTroops;
        /// <summary>For requests of troops.</summary>
        public TroopState Troops    { get => (TroopState)Record[StateAt];  internal set => Record[StateAt] = (byte)value; }
        /// <summary>Months that the troops need to arrive before the deadline, on top of the way, when it is told again.</summary>
        internal int FirstReminder  => Record[ReminderAt];
        internal int LastReminder   => Record[ReminderAt + 1];
        public bool IsOverdue       { get => Record[OverdueAt] != 0;       internal set => Record[OverdueAt] = value ? (byte)1 : (byte)0; }
        public bool IsActive        { get => Record[ActiveAt] != 0;        internal set => Record[ActiveAt] = value ? (byte)1 : (byte)0; }
        /// <summary>The player already knows that there is enough to answer the request.</summary>
        internal bool WasToldReady  { get => Record[ToldReadyAt] != 0;     set => Record[ToldReadyAt] = value ? (byte)1 : (byte)0; }
        /// <summary>The event that caused it, or -1.</summary>
        public int Parent           { get => Get(ParentAt);                internal set => Set(ParentAt, value); }

        /// <summary>How the news of what comes after each outcome tell the reason: because, by the way, although, or 6 to follow the table.</summary>
        internal int ReasonFor(int outcome) => Record[ReasonsAt + outcome];

        // Of an earthquake: how long it has lasted, the steps from one crack to the next, and the end of each of the four.
        private const int QuakeStepsAt = 58, QuakePaceAt = 60, QuakeWaitAt = 62, CracksAt = 64;
        internal int QuakeSteps { get => Get(QuakeStepsAt); set => Set(QuakeStepsAt, value); }
        internal int QuakePace  => Get(QuakePaceAt);
        internal int QuakeWait  { get => Get(QuakeWaitAt);  set => Set(QuakeWaitAt, value); }
        internal (int X, int Y) CrackAt(int crack) => (Get(CracksAt + crack * 4), Get(CracksAt + crack * 4 + 2));
        internal void SetCrack(int crack, (int X, int Y) end)
        {
            Set(CracksAt + crack * 4, end.X);
            Set(CracksAt + crack * 4 + 2, end.Y);
        }

        /// <summary>Copies everything from another event.</summary>
        internal void CopyFrom(ScenarioEvent other)
        {
            other.Record.CopyTo(Record);
            Set(NumberAt, number);
        }

        internal void ReplaceItems(Func<int, int> change)
        {
            for (int at = ItemAt; at < AmountAt; at += 2) Set(at, change(Get(at)));
        }

        /// <summary>Draws again the values that the scenario leaves to chance.</summary>
        internal void Roll(Random random)
        {
            foreach (int at in new[] { ItemAt, AmountAt, YearAt, RouteAt, PathAt }) Roll(at, random);
        }

        internal void RollYear(Random random) => Roll(YearAt, random);

        /// <summary>After each value come a fixed one, the least and the most. With a fixed one, the other two are alternatives to it.</summary>
        private void Roll(int at, Random random)
        {
            int @fixed = Get(at + 2), least = Get(at + 4), most = Get(at + 6);
            if (@fixed >= 0)
            {
                var choices = new[] { @fixed, least, most }.Where(value => value >= 0).ToArray();
                Set(at, choices[random.Next(choices.Length)]);
            }
            else if (least >= 0 && most > least) Set(at, random.Next(least, most));
        }

        private int Get(int at) => ReadInt16LittleEndian(Record[at..]);
        private void Set(int at, int value) => WriteInt16LittleEndian(Record[at..], (short)value);
    }

    /// <summary>Whose army attacks the city.</summary>
    public enum ArmyKind { Foreign = 1, Pharaoh, Egyptian, Bedouin }

    /// <summary>What happened to a gift, with the numbers that the original saves.</summary>
    public enum GiftState : byte { New, Offered, OfferAgain, OfferedAgain, OfferLast, OfferedLast, Accepted, Refused, TooLate, Done }

    /// <summary>The list of events of a scenario.</summary>
    internal readonly struct EventList(byte[] chunk)
    {
        public int Count => Math.Clamp(ReadInt32LittleEndian(chunk), 0, ScenarioEvent.Most);
        public ScenarioEvent this[int number] => new(chunk, number);
        public bool Has(int number) => number >= 0 && number < Count && this[number].Kind != EventKind.None;

        public IEnumerable<ScenarioEvent> All
        {
            get
            {
                for (int i = 0; i < Count; i++) yield return this[i];
            }
        }

        /// <summary>A place for one more event. When there is no more room, it takes that of a copy that is over, but not of one to keep.</summary>
        public ScenarioEvent? Add(int kept)
        {
            int count = Count;
            if (count < ScenarioEvent.Most)
            {
                WriteInt32LittleEndian(chunk, count + 1);
                return this[count];
            }
            foreach (var each in All)
                if (each is { Trigger: EventTrigger.Spent, IsActive: false, Parent: >= 0 } && each.Number != kept) return each;
            return null;
        }
    }
}
