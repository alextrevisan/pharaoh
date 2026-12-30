using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    public enum FestivalSize { None, Common, Lavish, Grand }

    /// <summary>Why a festival cannot be ordered.</summary>
    public enum FestivalProblem { None, NoSquare, NoCredit, Preparing }

    /// <summary>
    /// The festivals that the city holds for the gods, which take some months to prepare. They please the people and
    /// the god, but less if the last ones are still remembered.
    /// </summary>
    public class Festivals
    {
        private const int Gift = 4; // the size of the one that Bast gives
        private const int Remembered = 12;
        private const int FirstMessage = 137;
        private const int PeoplePerJar = 500, JarOfBeer = 100;

        // For each size, from the common one on. The people are those that add a deben to the price.
        private static readonly (int People, int Base, int Months)[] Prices = [(20, 10, 2), (10, 20, 3), (5, 40, 4)];
        // What the people and the god gain with each size, if no festival is remembered and if one is. With two it is nothing.
        // It is remembered since it was ordered, so that a festival on time already counts itself.
        private static readonly (int Joy, int Kindness)[] First = [(6, 1), (10, 2), (15, 3)], Second = [(2, 1), (3, 2), (5, 5)];
        private const int JoyOfGift = 15, KindnessOfGift = 3;

        private readonly SavedCity _city;
        private readonly Storage _storage;

        internal Festivals(SavedCity city, Storage storage) => (_city, _storage) = (city, storage);

        /// <summary>A festival took place, told by the message with this number.</summary>
        internal event Action<int>? Held;
        /// <summary>The same with the size, also for the one that Bast gives.</summary>
        internal event Action<int>? Celebrated;

        /// <summary>The size of the festival being prepared, or none.</summary>
        public FestivalSize Preparing => (FestivalSize)Math.Min((int)FestivalSize.Grand, this[FestivalFact.Size]);

        /// <summary>How long until the festival being prepared.</summary>
        public int MonthsLeft => this[FestivalFact.MonthsLeft];
        public int MonthsSinceLast => this[FestivalFact.MonthsSince];

        /// <summary>Two festivals are still remembered: another one is worth nothing until one of them is forgotten.</summary>
        public bool IsTired => this[FestivalFact.Joy] > 0 && this[FestivalFact.Glow] > 0;

        /// <summary>The god and the size chosen the last time.</summary>
        public int ChosenGod { get => this[FestivalFact.ChosenGod]; set => this[FestivalFact.ChosenGod] = value; }
        public FestivalSize ChosenSize
        {
            get => (FestivalSize)Math.Clamp(this[FestivalFact.ChosenSize], (int)FestivalSize.Common, (int)(HasBeer ? FestivalSize.Grand : FestivalSize.Lavish));
            set => this[FestivalFact.ChosenSize] = (int)value;
        }

        public int CostOf(FestivalSize size) => _city.Population / Prices[(int)size - 1].People + Prices[(int)size - 1].Base;

        /// <summary>The beer for a grand festival.</summary>
        public int Beer => (_city.Population / PeoplePerJar + 1) * JarOfBeer;
        public bool HasBeer => _storage.StockFor(StoreUsers.Festivals, Building.Beer) >= Beer;

        /// <summary>The longest that the festival being prepared may take when no other one delays it.</summary>
        public int UsualMonths => Preparing == FestivalSize.None ? 0 : Prices[(int)Preparing - 1].Months;

        public FestivalProblem Problem => Preparing != FestivalSize.None ? FestivalProblem.Preparing
            : _city.Funds <= Construction.CreditLimit ? FestivalProblem.NoCredit
            : _city.Gods.Square == null ? FestivalProblem.NoSquare : FestivalProblem.None;

        /// <summary>Pays for the festival that was chosen, which starts being prepared. False if it cannot be.</summary>
        public bool Order()
        {
            if (Problem != FestivalProblem.None || _city.Permissions.RoleOf(ChosenGod) == 0) return false;
            var size  = ChosenSize;
            int index = (int)size - 1, cost = CostOf(size), beer = Beer;
            this[FestivalFact.God]        = ChosenGod;
            this[FestivalFact.Size]       = (int)size;
            this[FestivalFact.MonthsLeft] = Prices[index].Months;
            if (this[FestivalFact.Joy] == 0) this[FestivalFact.Joy] = Remembered;
            else if (this[FestivalFact.Glow] == 0) this[FestivalFact.Glow] = Remembered;
            else this[FestivalFact.MonthsLeft] += this[FestivalFact.Joy];

            _city.Funds -= cost;
            _city.Accounts.Add(Entry.Requests, cost);
            if (size == FestivalSize.Grand)
                _storage.TakeFromYards(StoreUsers.Festivals, Building.Beer, beer);
            return true;
        }

        internal void TurnMonth()
        {
            this[FestivalFact.MonthsSince]++;
            Prepare();
        }

        /// <summary>Bast holds a festival at once for all the other gods. The one being prepared is lost.</summary>
        internal void HoldForBast()
        {
            this[FestivalFact.Size]       = Gift;
            this[FestivalFact.MonthsLeft] = 1;
            this[FestivalFact.Joy]        = 1;
            this[FestivalFact.God]        = 0;
            Prepare();
            for (int god = 0; god < Gods.Bast; god++) _city.Gods.SetMonthsSinceFestival(god, 0);
        }

        private void Prepare()
        {
            if (this[FestivalFact.Joy] != 0) this[FestivalFact.Joy]--;
            if (this[FestivalFact.Glow] != 0) this[FestivalFact.Glow]--;
            if (this[FestivalFact.Size] <= 0 || --this[FestivalFact.MonthsLeft] > 0) return;

            int size = this[FestivalFact.Size], god = this[FestivalFact.God];
            if (this[FestivalFact.Joy] <= 0) Please(size, god, size == Gift ? (JoyOfGift, KindnessOfGift) : First[size - 1]);
            else if (this[FestivalFact.Glow] <= 0) Please(size, god, Second[size - 1]);
            this[FestivalFact.MonthsSince] = 1;
            _city.Gods.SetMonthsSinceFestival(god, 0);
            this[FestivalFact.Size]       = 0;
            this[FestivalFact.MonthsLeft] = 0;
            if (size != Gift) Held?.Invoke(FirstMessage + size - 1);
            Celebrated?.Invoke(size);
        }

        private void Please(int size, int god, (int Joy, int Kindness) gain)
        {
            foreach (int each in size == Gift ? Enumerable.Range(0, Gods.Bast) : [god])
                _city.Gods.SetDivine(Divine.Mood, each, _city.Gods.DivineOf(Divine.Mood, each) + gain.Kindness);
            _city.ChangeSpirits(gain.Joy);
        }

        private int this[FestivalFact fact]
        {
            get => _city.Gods.FestivalOf(fact);
            set => _city.Gods.SetFestival(fact, value);
        }
    }
}
