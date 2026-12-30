using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

/// <summary>The rules of a city that says only what a test gives it, and for the rest what a city without rules says.</summary>
internal sealed class TestRules : ICityRules
{
    public Func<int, int, bool>? IsOccupied { get; init; }
    public Func<int, int, IReadOnlyCollection<(int X, int Y)>?>? MonumentAt { get; init; }
    public Func<int, int, bool>? IsIndestructible { get; init; }
    public Func<int, bool>? HasBuilding { get; init; }
    public Func<bool>? HasAllForts { get; init; }
    public Func<bool>? HasAllDocks { get; init; }
    public Func<bool>? HasAllWarshipWharves { get; init; }
    public Func<Obelisk, BuildResult?>? WhyNoObelisk { get; init; }
    public Func<BuildResult?>? WhyNoSunTemple { get; init; }
    public Func<bool>? HasSandstoneForMausoleum { get; init; }
    public Func<int, int, (int X, int Y)?>? LoneFerryAt { get; init; }
    public Func<int, int, int>? FertilityAt { get; init; }
    public Func<(int X, int Y), GameImage?>? LandAt { get; init; }

    bool ICityRules.IsOccupied(int x, int y) => IsOccupied?.Invoke(x, y) ?? false;
    IReadOnlyCollection<(int X, int Y)>? ICityRules.MonumentAt(int x, int y) => MonumentAt?.Invoke(x, y);
    bool ICityRules.IsIndestructible(int x, int y) => IsIndestructible?.Invoke(x, y) ?? false;
    bool? ICityRules.HasBuilding(int type) => HasBuilding?.Invoke(type);
    bool ICityRules.HasAllForts => HasAllForts?.Invoke() ?? false;
    bool ICityRules.HasAllDocks => HasAllDocks?.Invoke() ?? false;
    bool ICityRules.HasAllWarshipWharves => HasAllWarshipWharves?.Invoke() ?? false;
    BuildResult? ICityRules.WhyNoObelisk(Obelisk obelisk) => WhyNoObelisk?.Invoke(obelisk);
    BuildResult? ICityRules.WhyNoSunTemple() => WhyNoSunTemple?.Invoke();
    bool ICityRules.HasSandstoneForMausoleum => HasSandstoneForMausoleum?.Invoke() ?? true;
    (int X, int Y)? ICityRules.LoneFerryAt(int x, int y) => LoneFerryAt?.Invoke(x, y);
    int? ICityRules.FertilityAt(int x, int y) => FertilityAt?.Invoke(x, y);
    GameImage? ICityRules.LandAt((int X, int Y) at) => LandAt?.Invoke(at);
}
