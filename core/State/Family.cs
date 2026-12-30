using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>How much of the savings a gift to Egypt takes.</summary>
    public enum GiftSize { Modest, Generous, Lavish }

    /// <summary>
    /// The rank of the family of the player and its own money. The salary comes from the city, and the savings may go
    /// back to it or turn into gifts, which improve the standing in the kingdom.
    /// </summary>
    public sealed class Family
    {
        /// <summary>From village elder, 0, to Pharaoh.</summary>
        public const int HighestRank = 10;

        private const int DeepestDebt = -5000;
        private const int MonthsToForget = 12, MostGifts = 4, NamesPerSize = 4;

        /// <summary>What each rank earns in a month.</summary>
        private static readonly int[] Salaries = [0, 2, 5, 8, 12, 20, 30, 40, 60, 80, 100];

        // What each size does to the rating of the kingdom, after so many recent gifts.
        private static readonly int[][] Gains = [[3, 5, 10], [1, 3, 5], [0, 1, 3], [0, 0, 1]];

        private static readonly FamilyFact[] Names = [FamilyFact.ModestName, FamilyFact.GenerousName, FamilyFact.LavishName];

        private readonly SavedCity _city;

        internal Family(SavedCity city) => _city = city;

        public int Rank => _city[FamilyFact.Rank];
        public int Savings { get => _city[FamilyFact.Savings]; internal set => _city[FamilyFact.Savings] = value; }
        /// <summary>What thieves took from the savings this year.</summary>
        public int StolenThisYear => _city[FamilyFact.Stolen];

        /// <summary>The rank whose salary the player gets, which may not be the one of the player.</summary>
        public int SalaryRank => _city[FamilyFact.SalaryRank];
        /// <summary>Deben in a month.</summary>
        public int Salary => _city[FamilyFact.Salary];
        /// <summary>Those who go on governing after they won get no salary.</summary>
        public bool MayHaveSalary => _city[FamilyFact.MonthsAfterVictory] <= 0;
        public bool HasMansion => _city.Buildings().Any(b => BuildingCatalog.IsMansion(b.Type));

        public static int SalaryOf(int rank) => Salaries[rank];

        public void ChooseSalary(int rank)
        {
            if (!MayHaveSalary || rank is < 0 or > HighestRank) return;
            _city[FamilyFact.SalaryRank] = rank;
            _city[FamilyFact.Salary]     = Salaries[rank];
        }

        /// <summary>Starts a mission with what the family has from the ones before.</summary>
        internal void Start(int savings)
        {
            int rank = _city.Scenario.Rank;
            _city[FamilyFact.Rank]       = rank;
            _city[FamilyFact.SalaryRank] = Math.Clamp(rank, 0, HighestRank);
            _city[FamilyFact.Salary]     = Salaries[_city[FamilyFact.SalaryRank]];
            Savings                      = savings;
        }

        internal void TurnMonth()
        {
            _city[FamilyFact.HasMansion] = HasMansion ? 1 : 0;
            if (_city.Funds > DeepestDebt && HasMansion)
            {
                _city.Accounts.Add(Entry.Salary, Salary);
                Savings     += Salary;
                _city.Funds -= Salary;
            }
            if (++_city[FamilyFact.MonthsSinceGift] >= MonthsToForget) _city[FamilyFact.RecentGifts] = 0;
        }

        internal void TurnYear() => _city[FamilyFact.Stolen] = 0;

        /// <summary>A thief takes part of the savings.</summary>
        internal void Lose(int amount)
        {
            Savings                  -= amount;
            _city[FamilyFact.Stolen] += amount;
        }

        /// <summary>Gives savings to the city, no more than there are.</summary>
        public void Donate(int amount)
        {
            amount = Math.Clamp(amount, 0, Math.Max(0, Savings));
            Savings     -= amount;
            _city.Funds += amount;
            _city.Accounts.Add(Entry.Donations, amount);
        }

        public int MonthsSinceGift => _city[FamilyFact.MonthsSinceGift];

        public int CostOf(GiftSize size) => size switch
        {
            GiftSize.Modest   => Savings / 8 + 20,
            GiftSize.Generous => Savings / 4 + 50,
            _                 => Savings / 2 + 100,
        };

        public bool CanSend(GiftSize size) => CostOf(size) <= Savings;

        /// <summary>Which of the four gifts of that size is the next one.</summary>
        public int NameOf(GiftSize size) => _city[Names[(int)size]];

        /// <summary>Sends a gift to Egypt. The more of them there were lately, the less they are worth. False if the savings do not reach.</summary>
        public bool Send(GiftSize size)
        {
            if (!CanSend(size)) return false;
            int recent = _city[FamilyFact.RecentGifts];
            Savings -= CostOf(size);
            if (recent < Gains.Length) _city.Ratings.Kingdom = Math.Clamp(_city.Ratings.Kingdom + Gains[recent][(int)size], 0, 100);
            _city[FamilyFact.RecentGifts]     = Math.Min(recent + 1, MostGifts);
            _city[FamilyFact.MonthsSinceGift] = 0;
            _city[Names[(int)size]]           = (NameOf(size) + 1) % NamesPerSize;
            return true;
        }
    }

    /// <summary>Where the city keeps what there is to know about the family and about its standing in the kingdom.</summary>
    internal enum FamilyFact
    {
        Rank = 36388, Savings = 36392, SalaryRank = 30324, Salary = 30320, HasMansion = 37748, Stolen = 37212, MonthsAfterVictory = 36524,
        MonthsSinceGift = 36660, RecentGifts = 36664, ModestName = 36672, GenerousName = 36676, LavishName = 36680,
        TributeMissing = 36544, YearsWithoutTribute = 36548,
        HelpTaken = 36464, DebtTold = 36468, MonthsInDebt = 37380, YearsInDebt = 37384,
        // What harmed the rating of the kingdom, and how it went in the last year.
        SalaryExcess = 36696, Delay = 36700, Events = 36704, KingdomLastYear = 36708, Trend = 36712,
    }
}
