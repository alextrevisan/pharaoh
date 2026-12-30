namespace Pharaoh.Core.State
{
    /// <summary>Where the money comes from.</summary>
    public interface ITreasury
    {
        int Funds { get; }
        /// <summary>Pays for a construction, or gives the money back if negative.</summary>
        void Pay(int cost);
    }
}
