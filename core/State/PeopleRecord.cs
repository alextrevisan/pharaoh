using System;
using System.Linq;

namespace Pharaoh.Core.State
{
    /// <summary>Who lives in the city: how many they are, now and in the months before, their ages, the places in their houses and what they feel.</summary>
    public sealed class PeopleRecord
    {
        /// <summary>How many people there are of each age is known up to this one.</summary>
        public const int Ages = 100;

        private const int CountAt = 18940, MostAt = 36980, ArrivalsAt = 28948, CapacityAt = 18956, RoomAt = 18960, SlumsAt = 36963;
        private const int AgesAt = 28572, OldestArrival = 50;
        // The population at the end of each month. When the list is full it starts again.
        private const int HistoryAt = 18964, NextMonthAt = 28564, MonthsRecordedAt = 28568, MonthsOfHistory = 2400;

        private readonly byte[] _data, _milestones;

        internal PeopleRecord(byte[] data, byte[] milestones) => (_data, _milestones) = (data, milestones);

        public int Count
        {
            get => _data.Int(CountAt);
            internal set
            {
                _data.SetInt(CountAt, value);
                if (value > Most) _data.SetInt(MostAt, value);
            }
        }

        /// <summary>The most people who ever lived here.</summary>
        public int Most => _data.Int(MostAt);

        /// <summary>One of the numbers about what people feel and do.</summary>
        internal int this[PeopleFact fact] { get => _data.Int((int)fact); set => _data.SetInt((int)fact, value); }

        /// <summary>How people feel, from 0 to 100.</summary>
        public int Mood => this[PeopleFact.Mood];

        /// <summary>Those who live in huts only change their mood every other time.</summary>
        internal bool IsTimeForSlums { get => _data[SlumsAt] != 0; set => _data[SlumsAt] = value ? (byte)1 : (byte)0; }

        /// <summary>Marks a milestone of the population, from 0. False if it was marked before.</summary>
        internal bool Reach(int milestone)
        {
            ref byte mark = ref _milestones[milestone + 1];
            if (mark != 0) return false;
            mark = 1;
            return true;
        }

        public int ArrivalsThisMonth { get => _data.Int(ArrivalsAt); internal set => _data.SetInt(ArrivalsAt, value); }

        /// <summary>Places for more people in all the houses that can be reached.</summary>
        public int Room => _data.Int(RoomAt);

        internal void SetHousing(int capacity, int room)
        {
            _data.SetInt(CapacityAt, capacity);
            _data.SetInt(RoomAt, room);
        }

        /// <summary>Adds residents, with random ages.</summary>
        internal void Add(int count, Random random)
        {
            Count += count;
            for (int i = 0; i < count; i++) ChangeAge(random.Next(OldestArrival), 1);
        }

        internal void Remove(int count, Random random)
        {
            Count = Math.Max(0, Count - count);
            for (int i = 0; i < count; i++)
            {
                var present = Enumerable.Range(0, Ages).Where(age => Aged(age) > 0).ToArray();
                if (present.Length == 0) return;
                ChangeAge(present[random.Next(present.Length)], -1);
            }
        }

        public int Aged(int age) => _data.UShort(AgesAt + age * 2);
        internal int Aged(int youngest, int oldest) => Enumerable.Range(youngest, oldest - youngest + 1).Sum(Aged);

        private void ChangeAge(int age, int change) => _data.SetUShort(AgesAt + age * 2, Aged(age) + change);

        /// <summary>Keeps how many they are at the end of a month.</summary>
        internal void Record()
        {
            int month = _data.Int(NextMonthAt);
            _data.SetInt(HistoryAt + month * 4, Count);
            _data.SetInt(NextMonthAt, (month + 1) % MonthsOfHistory);
            _data.SetInt(MonthsRecordedAt, MonthsRecorded + 1);
        }

        public int MonthsRecorded => _data.Int(MonthsRecordedAt);

        /// <summary>How many they were in the last months, from the oldest one. Those that have not come yet are zero, at the end.</summary>
        public int[] History(int months)
        {
            int first = MonthsRecorded > months ? _data.Int(NextMonthAt) - months + MonthsOfHistory : 0;
            return Enumerable.Range(first, months).Select(month => _data.Int(HistoryAt + month % MonthsOfHistory * 4)).ToArray();
        }
    }

    /// <summary>
    /// Where the city keeps what people feel and how that makes them come or leave. The flow is a percentage of the
    /// most that may come in a day, or leave if it is negative.
    /// </summary>
    internal enum PeopleFact
    {
        Mood = 18920, LastMood = 36624, Complaint = 36632, Wages = 30176, UsualWages = 30180,
        WagesThisYear = 36532, WagesLastYear = 36736,
        FewLeaving = 28872, FewComing = 28876, Refused = 28928, Flow = 28932, DaysToLeave = 28940, DaysToCome = 28944,
    }
}
