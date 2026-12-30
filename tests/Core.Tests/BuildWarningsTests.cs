using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Xunit;

public class BuildWarningsTests
{
    private static BuildTool Of(int type) => BuildTool.For(BuildingCatalog.Find(type)!);
    private static BuildTool On(Site site, int type = 1) => BuildTool.For(new BuildingKind(type, 1, new("Pharaoh_General", 1), Site: site));

    // Tools that say nothing particular: no tool, houses, roads, clearing and a plain building.
    private static readonly BuildTool?[] Tools = [null, BuildTool.House, BuildTool.Road, BuildTool.Clear, On(Site.Anywhere)];

    [Theory]
    [InlineData(BuildResult.OutOfCredit, 1, "Out of credit!")]
    [InlineData(BuildResult.PlotsTooFar, 60, "Some plots are too far from a road")]
    [InlineData(BuildResult.NoWall, 39, "Must be next to a Wall to send out a patrol")]
    [InlineData(BuildResult.OnlyOne, 2, "You can only have one building of this type")]
    [InlineData(BuildResult.NoPalace, 87, "Your city cannot collect taxes without a Palace.")]
    [InlineData(BuildResult.NoComplex, 71, "You must build a Temple Complex first")]
    [InlineData(BuildResult.HasUpgrade, 72, "A Temple Complex can have only one Oracle and one Altar.")]
    [InlineData(BuildResult.NotOnComplex, 73, "You must place Oracles and Altars on a Temple Complex.")]
    [InlineData(BuildResult.TooManyForts, 50, "Your army has its full complement of Forts")]
    [InlineData(BuildResult.TooManyDocks, 204, "You may only have 10 docks active at once")]
    [InlineData(BuildResult.TooManyWarshipWharves, 82, "Your city has its full complement of Warship Wharves")]
    [InlineData(BuildResult.NoGraniteForSmallObelisk, 83, "You need 100 blocks of granite to build a small obelisk")]
    [InlineData(BuildResult.NoGraniteForLargeObelisk, 84, "You need 200 blocks of granite to build a large obelisk")]
    [InlineData(BuildResult.ObeliskUnderWay, 86, "You may only build one obelisk at a time")]
    [InlineData(BuildResult.NoSandstoneForSunTemple, 88, "You need 220 blocks of sandstone to build a sun temple")]
    [InlineData(BuildResult.SunTempleUnderWay, 89, "You can only have one sun temple under construction at a time")]
    [InlineData(BuildResult.NoSandstoneForMausoleum, 188, "You need 240 blocks of sandstone to build a mausoleum")]
    [InlineData(BuildResult.NoWayToWater, 212, "Monument's causeway must lead to water")]
    [InlineData(BuildResult.NotInCliff, 247, "Must build entirely over rocks")]
    [InlineData(BuildResult.NoWayIn, 0, "Must build on cleared land")]
    [InlineData(BuildResult.NoRiver, 54, "This inland lake has no access to the sea.")]
    [InlineData(BuildResult.BusyBridge, 53, "Can't demolish Bridge with people on it")]
    [InlineData(BuildResult.NeedsOtherBank, 65, "Please place the other Ferry Landing")]
    [InlineData(BuildResult.NoOtherBank, 66, "There is no valid spot for this Ferry Landing")]
    public void Says_the_same_whatever_the_tool(BuildResult result, int line, string fallback) =>
        Assert.All(Tools, tool => Assert.Equal(new BuildWarnings.Warning(line, fallback), BuildWarnings.For(result, tool)));

    [Fact]
    public void Tells_that_the_land_is_not_cleared_unless_clearing_it()
    {
        Assert.Null(BuildWarnings.For(BuildResult.Blocked, BuildTool.Clear));
        Assert.All(Tools.Where(tool => tool != BuildTool.Clear),
            tool => Assert.Equal(new BuildWarnings.Warning(0, "Must build on cleared land"), BuildWarnings.For(BuildResult.Blocked, tool)));
    }

    [Fact]
    public void Tells_how_close_to_a_road_a_shrine_must_be()
    {
        Assert.All(Enumerable.Range(140, 5), shrine => Assert.Equal(
            new BuildWarnings.Warning(205, "Shrines must be within two spaces of a road to affect the city"), BuildWarnings.For(BuildResult.NoRoad, Of(shrine))));
        Assert.All(Tools.Append(Of(139)).Append(Of(145)),
            tool => Assert.Equal(new BuildWarnings.Warning(9, "This building needs road access"), BuildWarnings.For(BuildResult.NoRoad, tool)));
    }

    [Theory]
    [InlineData(Site.Anywhere, 56, "Build Reed Gatherers near marshland.")]
    [InlineData(Site.Groundwater, 74, "This structure needs groundwater. Build on a grassy area.")]
    [InlineData(Site.NearWater, 19, "Build Clay Pits close to water")]
    [InlineData(Site.NearRock, 20, "Build this next to rocky areas")]
    [InlineData(Site.NearAnyRock, 20, "Build this next to rocky areas")]
    [InlineData(Site.NearOre, 20, "Build this next to rocky areas")]
    [InlineData(Site.NearTrees, 21, "Build Wood Cutters next to trees")]
    [InlineData(Site.NearMarsh, 56, "Build Reed Gatherers near marshland.")]
    [InlineData(Site.Crossing, 75, "You must place this entertainment venue over an intersection.")]
    [InlineData(Site.Farmland, 18, "Build farms on meadow (look for yellow grass)")]
    [InlineData(Site.PavedRoad, 56, "Build Reed Gatherers near marshland.")]
    [InlineData(Site.Road, 64, "You can only build Roadblocks on roads")]
    [InlineData(Site.Shore, 23, "Scout along the river to find a suitable site")]
    [InlineData(Site.River, 23, "Scout along the river to find a suitable site")]
    [InlineData(Site.ThickWall, 47, "You can only build Towers on thick Walls")]
    [InlineData(Site.Bank, 23, "Scout along the river to find a suitable site")]
    public void Tells_what_the_site_lacks(Site site, int line, string fallback) =>
        Assert.Equal(new BuildWarnings.Warning(line, fallback), BuildWarnings.For(BuildResult.WrongSite, On(site)));

    [Fact]
    public void Tells_where_the_festival_square_goes() => Assert.Equal(
        new BuildWarnings.Warning(213, "Build the Festival Square over a road intersection"), BuildWarnings.For(BuildResult.WrongSite, Of(209)));

    [Fact]
    public void Tells_of_marshland_when_the_tool_has_no_kind() => Assert.All([null, BuildTool.House, BuildTool.Road, BuildTool.Clear],
        (BuildTool? tool) => Assert.Equal(new BuildWarnings.Warning(56, "Build Reed Gatherers near marshland."), BuildWarnings.For(BuildResult.WrongSite, tool)));

    [Fact]
    public void Every_refusal_has_its_warning() => Assert.Equal([BuildResult.Done, BuildResult.Indestructible],
        Enum.GetValues<BuildResult>().Where(result => BuildWarnings.For(result, null) == null));

    [Fact]
    public void Says_nothing_of_what_is_done_or_cannot_be_destroyed() => Assert.All(Tools, tool =>
    {
        Assert.Null(BuildWarnings.For(BuildResult.Done, tool));
        Assert.Null(BuildWarnings.For(BuildResult.Indestructible, tool));
    });

    // What there is only one of at a time: the temple complex and what is added to it, and the monuments.
    private static readonly int[] PutAway =
    [
        65, 66, 67, 68, 69, 211, 212, // complexes, altar and oracle
        183, 10183, // mastabas
        20183, 30183, 40183, 50183, 60183, 70183, 80183, 90183, 100183, 110183, 120183, 130183, 140183, 150183, 160183, 170183, 180183, // pyramids
        207, 208, 210, 213, 230, // obelisks, sphinx, sun temple and Abu Simbel
        222, 10222, 20222, 229, 234, 235, 236, // mausoleums and royal tombs
        225, 227, 228, // Alexandrian monuments
    ];

    [Fact]
    public void Puts_away_the_tool_of_what_was_built_once()
    {
        Assert.All(PutAway, type => Assert.NotNull(BuildingCatalog.Find(type)));
        Assert.All(BuildingCatalog.All, kind => Assert.Equal(PutAway.Contains(kind.Type), BuildWarnings.PutsToolAway(BuildResult.Done, BuildTool.For(kind))));
        Assert.All(Tools, tool => Assert.False(BuildWarnings.PutsToolAway(BuildResult.Done, tool)));
    }

    [Fact]
    public void Keeps_the_tool_when_nothing_was_built() => Assert.All(Enum.GetValues<BuildResult>().Where(result => result != BuildResult.Done),
        result => Assert.All(PutAway, type => Assert.False(BuildWarnings.PutsToolAway(result, Of(type)))));
}
