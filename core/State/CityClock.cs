using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    public enum TimePassed { Step, Day, Month, Year }

    /// <summary>The date in the city, which advances in steps.</summary>
    public sealed class CityClock
    {
        public const int StepsPerDay = 51, DaysPerMonth = 16, MonthsPerYear = 12;

        private const int StepChunk = 34, DayChunk = 35, MonthChunk = 36, YearChunk = 37, TotalDays = 38, TotalMonths = 39;

        private readonly SaveFile _file;

        internal CityClock(SaveFile file) => _file = file;

        internal static bool IsIn(SaveFile file) => new[] { StepChunk, DayChunk, MonthChunk, YearChunk }.All(chunk => file[chunk].Length == sizeof(int));

        public int Step  => _file[StepChunk].Int();
        public int Day   => _file[DayChunk].Int();
        /// <summary>From 0 to 11.</summary>
        public int Month => _file[MonthChunk].Int();
        /// <summary>Negative is BC; there is no year 0.</summary>
        public int Year  => _file[YearChunk].Int();

        /// <summary>The first step of a year.</summary>
        internal void Start(int year)
        {
            foreach (int chunk in new[] { StepChunk, DayChunk, MonthChunk }) _file[chunk].SetInt(0, 0);
            _file[YearChunk].SetInt(0, year);
        }

        /// <summary>Advances one step. Returns what turned: nothing, the day, the month or the year.</summary>
        public TimePassed Advance()
        {
            if (Next(StepChunk, StepsPerDay)) return TimePassed.Step;
            Count(TotalDays);
            if (Next(DayChunk, DaysPerMonth)) return TimePassed.Day;
            Count(TotalMonths);
            if (Next(MonthChunk, MonthsPerYear)) return TimePassed.Month;
            _file[YearChunk].SetInt(0, Year == -1 ? 1 : Year + 1);
            return TimePassed.Year;

            void Count(int chunk) => _file[chunk].SetInt(0, _file[chunk].Int() + 1);

            bool Next(int chunk, int length)
            {
                int value = _file[chunk].Int() + 1;
                _file[chunk].SetInt(0, value < length ? value : 0);
                return value < length;
            }
        }
    }
}
