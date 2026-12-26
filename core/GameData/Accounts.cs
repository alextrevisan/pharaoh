using System;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.GameData
{
    /// <summary>What money comes from and goes to.</summary>
    public enum Entry { Taxes, Exports, Gold, Imports, Wages, Construction, Interest, Salary, Theft, Requests, Donations }

    /// <summary>The money of the city this year and the last one, kept in the data of the saved game.</summary>
    public sealed class Accounts
    {
        public const int HighestTaxRate = 25;
        internal const int End = 37260;

        private const int TaxRateAt = 18912, UntaxedAt = 30236, RegisteredAt = 30200, BalanceAt = 30356, TotalsAt = 30332, NetAt = 30348;

        /// <summary>Where the original keeps each entry: this year, last year and what its panel shows of this year.</summary>
        private static readonly (int This, int Last, int Shown)[] Places =
        [
            (30228, 30248, 30244), (30268, 30272, 0), (37256, 37252, 0), (30276, 30280, 0), (30188, 30196, 30192),
            (30308, 30304, 0), (30284, 30288, 30292), (30328, 30312, 30316), (30300, 30296, 0), (37168, 37164, 0), (36400, 36396, 0),
        ];
        private static readonly Entry[] Incomes  = [Entry.Taxes, Entry.Exports, Entry.Gold, Entry.Donations];
        private static readonly Entry[] Expenses =
            [Entry.Imports, Entry.Wages, Entry.Construction, Entry.Interest, Entry.Salary, Entry.Theft, Entry.Requests];

        private readonly byte[] _data;

        internal Accounts(byte[] data) => _data = data;

        private int this[int at]
        {
            get => ReadInt32LittleEndian(_data.AsSpan(at));
            set => WriteInt32LittleEndian(_data.AsSpan(at), value);
        }

        /// <summary>Percentage of what the houses could pay.</summary>
        public int TaxRate
        {
            get => this[TaxRateAt];
            set => this[TaxRateAt] = Math.Clamp(value, 0, HighestTaxRate);
        }

        public int ThisYear(Entry entry) => this[Places[(int)entry].This];
        public int LastYear(Entry entry) => this[Places[(int)entry].Last];

        public int Income         => Total(Incomes, ThisYear);
        public int Spent          => Total(Expenses, ThisYear);
        /// <summary>With the tribute, which is only paid when the year ends.</summary>
        public int IncomeLastYear => this[TotalsAt];
        public int SpentLastYear  => this[TotalsAt + 8];
        public int TributeLastYear => SpentLastYear - Total(Expenses, LastYear);
        /// <summary>The treasury when the year began.</summary>
        public int BalanceLastYear => this[BalanceAt];

        /// <summary>Taxes nobody collected this year, and the percentage of the people a collector visits.</summary>
        public int Uncollected { get => this[UntaxedAt]; internal set => this[UntaxedAt] = value; }
        public int Registered  => this[RegisteredAt + 24];

        /// <summary>The collectors visit less than half of the people.</summary>
        public bool IsMostlyUntaxed => this[RegisteredAt] + this[RegisteredAt + 4] < this[RegisteredAt + 8] + this[RegisteredAt + 12];

        internal void Add(Entry entry, int amount) => this[Places[(int)entry].This] += amount;

        internal void SetTaxed(int people, int nobles, int others, int otherNobles)
        {
            int[] values = [people, nobles, others, otherNobles, Share(people, others), Share(nobles, otherNobles), Share(people + nobles, others + otherNobles)];
            for (int i = 0; i < values.Length; i++) this[RegisteredAt + i * 4] = values[i];

            static int Share(int part, int rest) => part + rest == 0 ? 0 : part * 100 / (part + rest);
        }

        internal void SetBalance(int funds) => this[BalanceAt] = funds;

        /// <summary>This year becomes the last one.</summary>
        internal void TurnYear()
        {
            foreach (var (thisYear, lastYear, shown) in Places)
            {
                this[lastYear] = this[thisYear];
                this[thisYear] = 0;
                if (shown != 0) this[shown] = 0;
            }
            Uncollected       = 0;
            this[TotalsAt]     = Total(Incomes, LastYear);
            this[TotalsAt + 8] = Total(Expenses, LastYear);
            this[NetAt]        = IncomeLastYear - SpentLastYear;
        }

        internal void PayTribute(int tribute)
        {
            this[TotalsAt + 8] += tribute;
            this[NetAt]        -= tribute;
        }

        private static int Total(Entry[] entries, Func<Entry, int> amount)
        {
            int total = 0;
            foreach (var entry in entries) total += amount(entry);
            return total;
        }
    }
}
