namespace Pharaoh.Core.GameData
{
    /// <summary>How a mission ended.</summary>
    public sealed record MissionResult(int Mission, int Kingdom, int Population, int Funds, int Months, int Difficulty)
    {
        private const int PointsPerRating = 10;

        public int Culture { get; init; }
        public int Prosperity { get; init; }
        /// <summary>What the family takes to the next mission.</summary>
        public int Savings { get; init; }

        /// <summary>One result of the original is known, and this fits it: funds plus ten for each point of rating.</summary>
        public int Score => Funds + PointsPerRating * Kingdom;
    }
}
