using System.Runtime.CompilerServices;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Placement.Rules;
using Xunit;

/// <summary>
/// Building goes on as in Placement.expected. When something is meant to change, UPDATE_PLACEMENT=1 writes that file again:
/// UPDATE_PLACEMENT=1 dotnet test tests/Core.Tests --filter PlacementRulesTests. That run always fails, as it compares nothing.
/// </summary>
public class PlacementRulesTests
{
    public static TheoryData<int> Kinds => new(Placement.Types);
    public static TheoryData<string> Stories => new(Placement.StoryNames);

    [Theory, MemberData(nameof(Kinds))]
    public void EachKindGoesWhereItWent(int type) => AssertAsBefore($"{type}", Placement.Of(type));

    [Theory, MemberData(nameof(Stories))]
    public void TheMouseBuildsWhatItBuilt(string story) => AssertAsBefore(story, Placement.Tell(story));

    [Fact]
    public void TheFileHasNothingElse()
    {
        var names = Placement.Types.Select(type => $"{type}").Concat(Placement.StoryNames).ToHashSet();
        Assert.Empty(Before.Value.Keys.Where(key => !names.Contains(key.Split('/')[0])));
    }

    /// <summary>Without this the places would prove nothing.</summary>
    [Fact]
    public void EachKindIsBuiltSomewhereAndRefusedElsewhere()
    {
        Assert.All(Placement.Types, type =>
        {
            var tried = Placement.Of(type);
            Assert.Contains(tried, each => each.Line.Contains(" | undone"));
            Assert.Contains(tried, each => !each.Line.Contains(" | undone") && each.Line != "as home");
        });
    }

    [Fact]
    public void ThePreviewLeavesNothingBehind()
    {
        var (left, shown) = Placement.LeftBehind();
        Assert.Empty(left);
        Assert.Equal(2 * Placement.Types.Count, shown);
    }

    /// <summary>Most kinds are refused as soon as someone comes, even where they are shown. These are not.</summary>
    [Fact]
    public void SomeAreStillFineWhenSomeoneWalksIn() => Assert.Equal(
    [
        BuildingCatalog.Booth, BuildingCatalog.Bandstand, BuildingCatalog.Pavilion, BuildingCatalog.Plaza, TempleComplex.Altar, TempleComplex.Oracle, BuildingCatalog.WaterLift,
        BuildingCatalog.Dock, BuildingCatalog.FishingWharf, BuildingCatalog.Shipwright, BuildingCatalog.TransportWharf, BuildingCatalog.WarshipWharf, BuildingCatalog.Ferry, BuildingCatalog.LowBridge,
        .. MonumentPlan.All.Where(plan => plan is Pyramid { Causeway: not null }).Select(plan => plan.Type),
        BuildingCatalog.SmallTomb, BuildingCatalog.MediumTomb, BuildingCatalog.LargeTomb, BuildingCatalog.GrandTomb, AbuSimbel.Type, BuildingCatalog.Pharos, BuildingCatalog.Tower, BuildingCatalog.Gatehouse,
    ], Placement.UnmovedByWalkers());

    /// <summary>The order of the rules decides nothing, since only plain ground takes what others do too.</summary>
    [Fact]
    public void EachKindHasOneRule() => Assert.All(BuildingCatalog.All, kind =>
    {
        var rules = PlacementRule.All.Where(rule => rule.Handles(kind)).ToArray();
        Assert.IsType<PlainGroundRule>(rules[^1]);
        Assert.InRange(rules.Length, 1, 2);
        Assert.Same(rules[0], PlacementRule.For(kind));
    });

    [Fact]
    public void EachRuleHandlesSomething() => Assert.All(PlacementRule.All, rule => Assert.Contains(BuildingCatalog.All, kind => PlacementRule.For(kind) == rule));

    private static void AssertAsBefore(string name, IReadOnlyList<(string Key, string Line)> tried)
    {
        var before    = Before.Value.Where(each => each.Key.Split('/')[0] == name).ToDictionary();
        var now       = tried.ToDictionary(each => each.Key, each => each.Line);
        var different = before.Keys.Union(now.Keys).Where(key => before.GetValueOrDefault(key) != now.GetValueOrDefault(key)).ToArray();
        if (different.Length == 0) return;
        Assert.Fail(string.Join('\n', different.Select(key => $"{key}\n  expected {before.GetValueOrDefault(key) ?? "nothing"}\n  got      {now.GetValueOrDefault(key) ?? "nothing"}")) + Drawn());

        // Of the first case only: there may be hundreds of cells in each one.
        string Drawn()
        {
            foreach (string key in different)
                if (now.GetValueOrDefault(key, "").Split(' ').Except(before.GetValueOrDefault(key, "").Split(' ')).FirstOrDefault(word => word.StartsWith("drawn")) is { } drawn)
                    return $"\n{key} has {drawn}, as x,y:image,edge,terrain,bridge,mirror\n  {Placement.CellsOf(name)[drawn]}";
            return "";
        }
    }

    // Each line begins with its key, which has no spaces.
    private static readonly Lazy<Dictionary<string, string>> Before = new(() =>
    {
        if (Environment.GetEnvironmentVariable("UPDATE_PLACEMENT") == "1")
        {
            File.WriteAllLines(ExpectedPath(), Placement.Types.SelectMany(Placement.Of).Concat(Placement.StoryNames.SelectMany(Placement.Tell)).Select(each => $"{each.Key} {each.Line}"));
            throw new InvalidOperationException("Placement.expected was written again and nothing was compared. Run the tests without UPDATE_PLACEMENT.");
        }
        return File.ReadLines(ExpectedPath()).Select(line => line.Split(' ', 2)).ToDictionary(parts => parts[0], parts => parts[1]);
    });

    private static string ExpectedPath([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "Placement.expected");
}
