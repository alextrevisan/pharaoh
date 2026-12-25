namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// How often someone leaves a kind of building: the days between one and the next with all the workers, with three
    /// quarters of them, with half, with a quarter and with fewer.
    /// </summary>
    internal sealed record Pace(int All, int Most, int Half, int Quarter, int Few)
    {
        /// <summary>Those who look after the buildings and the law.</summary>
        public static readonly Pace Patrol = new(0, 1, 3, 7, 15);
        public static readonly Pace Water = new(1, 3, 7, 15, 29);
        /// <summary>Healers, jugglers and musicians.</summary>
        public static readonly Pace Healer = new(3, 7, 15, 29, 44);
        public static readonly Pace Priest = new(3, 7, 10, 15, 20);
        public static readonly Pace Scholar = new(5, 10, 25, 50, 100);
        public static readonly Pace Dancer = new(5, 10, 20, 35, 60);
        public static readonly Pace Pavilion = new(6, 12, 20, 40, 70);
        public static readonly Pace Player = new(7, 15, 30, 50, 80);
        public static readonly Pace Bazaar = new(2, 3, 4, 5, 10);
        public static readonly Pace WorkCamp = new(3, 7, 15, 29, 47);

        /// <summary>The days that have to go by, by the percentage of workers. Null if nobody leaves.</summary>
        public int? DaysFor(int staff) => staff switch
        {
            >= 100 => All,
            >= 75  => Most,
            >= 50  => Half,
            >= 25  => Quarter,
            > 0    => Few,
            _      => null,
        };
    }
}
