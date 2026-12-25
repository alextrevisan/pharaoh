namespace Pharaoh.Core.Simulation
{
    /// <summary>A monument that the scenario asks for: how much of it is done, or null if nobody began it, and where it is.</summary>
    public readonly record struct MonumentStanding(int Number, int? Progress, (int X, int Y) At);
}
