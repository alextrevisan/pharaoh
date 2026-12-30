namespace Pharaoh.Core.State
{
    /// <summary>What the city is judged by, and its health. Each goes from 0 to 100.</summary>
    public sealed class RatingsRecord
    {
        private const int CultureAt = 36004, ProsperityAt = 36008, MonumentAt = 36012, KingdomAt = 36016;
        private const int HealthDeservedAt = 18924, HealthAt = 18928, MalariasAt = 37160, PlaguesAt = 37720;

        private readonly byte[] _data;

        internal RatingsRecord(byte[] data) => _data = data;

        public int Culture    { get => _data.Int(CultureAt);    internal set => _data.SetInt(CultureAt, value); }
        public int Prosperity { get => _data.Int(ProsperityAt); internal set => _data.SetInt(ProsperityAt, value); }
        public int Monument   { get => _data.Int(MonumentAt);   internal set => _data.SetInt(MonumentAt, value); }
        public int Kingdom    { get => _data.Int(KingdomAt);    internal set => _data.SetInt(KingdomAt, value); }

        public int Health { get => _data.Int(HealthAt); internal set => _data.SetInt(HealthAt, value); }
        /// <summary>Where the health is going, which may be beyond 100.</summary>
        internal int HealthDeserved { get => _data.Int(HealthDeservedAt); set => _data.SetInt(HealthDeservedAt, value); }
        /// <summary>Houses that got malaria this month, and times that the plague broke out.</summary>
        internal int Malarias { get => _data.Int(MalariasAt); set => _data.SetInt(MalariasAt, value); }
        internal int Plagues  { get => _data.Int(PlaguesAt);  set => _data.SetInt(PlaguesAt, value); }
    }
}
