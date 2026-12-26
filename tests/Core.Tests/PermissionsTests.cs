using Pharaoh.Core.GameData;
using Xunit;

public class PermissionsTests
{
    private const int Education = 8, Storage = 5, Health = 9, Municipal = 10;

    private static Permissions With(byte[] lessons, params int[] flags) => new(Scenario(flags), lessons);

    // Only Bast is known.
    private static byte[] Scenario(int[] flags)
    {
        var scenario = new byte[1592];
        foreach (int flag in flags) scenario[1032 + flag * 2] = 1;
        scenario[18] = 1;
        return scenario;
    }

    [Fact]
    public void SecondMissionOpensTemplesAndBoothsWithItsLessons()
    {
        const int temple = 64, templeToOsiris = 60, shrine = 144;
        var permissions = new Permissions(Scenario([2, 7]), new byte[26], mission: 1);
        Assert.True(permissions.Allows(BuildingCatalog.GoldMine));
        Assert.False(permissions.Allows(temple));
        Assert.False(permissions.Allows(BuildingCatalog.Booth));

        permissions.Give(Lesson.Gods);
        Assert.True(permissions.Allows(temple) && permissions.Allows(shrine));
        Assert.False(permissions.Allows(templeToOsiris));
        Assert.False(permissions.Allows(BuildingCatalog.Booth));
        permissions.Give(Lesson.Entertainment);
        Assert.True(permissions.Allows(BuildingCatalog.Booth) && permissions.Allows(BuildingCatalog.JugglerSchool));
    }

    [Fact]
    public void FarmsAndWorkshopsNeedTheirResource()
    {
        const int clay = 11, barley = 14, papyrusMaker = 113;
        var permissions = new Permissions(Scenario([6, 7]), new byte[26], mission: 3,
            resources: new CityResources(new HashSet<int> { clay }, new HashSet<int> { barley }.Contains));
        Assert.True(permissions.Allows(BuildingCatalog.ClayPit) && permissions.Allows(BuildingCatalog.Potter));
        Assert.False(permissions.Allows(BuildingCatalog.BarleyFarm));
        Assert.True(permissions.Allows(BuildingCatalog.Brewery)); // the barley can be bought
        Assert.False(permissions.Allows(BuildingCatalog.GrainFarm) || permissions.Allows(papyrusMaker));
    }

    [Fact]
    public void ServicesNeedOnlyThePermissionAndWorkshopsWhatIsForSaleNow()
    {
        const int gems = 18, wood = 20, mortuaryFlag = 22, chariotFlag = 42;
        var sold = new HashSet<int>();
        var permissions = new Permissions(Scenario([7, mortuaryFlag, chariotFlag]), new byte[26], mission: 8, resources: new CityResources(new HashSet<int>(), sold.Contains));
        Assert.True(permissions.Allows(BuildingCatalog.Mortuary) && permissions.Allows(BuildingCatalog.ChariotMaker)); // with no linen and no wood
        Assert.False(permissions.Allows(BuildingCatalog.SenetHouse) || permissions.Allows(BuildingCatalog.Jeweler));
        sold.UnionWith([gems, wood]); // an event opens the route to a city that has them
        Assert.True(permissions.Allows(BuildingCatalog.Jeweler));
        Assert.False(new Permissions(Scenario([7]), new byte[26], mission: 5, resources: new CityResources(new HashSet<int> { gems }, sold.Contains)).Allows(BuildingCatalog.Jeweler));
    }

    [Fact]
    public void ZoosNeedACityWithGameAndStraw()
    {
        const int zooFlag = 45, meat = 8, straw = 9, grain = 1;
        bool Has(int[] made, int[] sold) => new Permissions(Scenario([7, zooFlag]), new byte[26], mission: 8, resources: new CityResources(made.ToHashSet(), sold.Contains)).Allows(BuildingCatalog.Zoo);
        Assert.False(Has([], []) || Has([meat], []) || Has([grain], []));
        Assert.True(Has([meat, grain], []) && Has([], [meat, straw]) && Has([grain], [meat]));
    }

    [Fact]
    public void RoadblocksComeWithBeautificationInTheThirdMission()
    {
        Assert.False(new Permissions(Scenario([7]), new byte[26], mission: 1).Allows(BuildingCatalog.Roadblock));
        Assert.True(new Permissions(Scenario([7]), new byte[26], mission: 3).Allows(BuildingCatalog.Roadblock));
        var third = new Permissions(Scenario([7]), new byte[26], mission: 2);
        Assert.False(third.Allows(BuildingCatalog.Roadblock));
        third.Give(Lesson.Beautification);
        Assert.True(third.Allows(BuildingCatalog.Roadblock));
    }

    [Fact]
    public void FirstMissionOpensWithItsLessons()
    {
        var permissions = With(new byte[26]);
        Assert.True(permissions.IsFirstMission);
        Assert.False(BuildingMenu.IsOpen(Storage, permissions.Allows));
        Assert.True(BuildingMenu.IsOpen(BuildingMenu.Housing, permissions.Allows));
        Assert.Equal([BuildingCatalog.Well], BuildingMenu.For(Health, permissions.Allows).Select(entry => entry.Type));

        permissions.Give(Lesson.Fire);
        Assert.Equal([BuildingCatalog.Firehouse], BuildingMenu.For(Municipal, permissions.Allows).Select(entry => entry.Type));
        permissions.Give(Lesson.Food);
        Assert.Equal([BuildingCatalog.Granary, BuildingCatalog.Bazaar],
            BuildingMenu.For(Storage, permissions.Allows).Select(entry => entry.Type));
    }

    [Fact]
    public void OtherMissionsFollowTheScenario()
    {
        var permissions = With(new byte[26], 7, 18);
        Assert.False(permissions.IsFirstMission);
        Assert.Equal([BuildingCatalog.Granary], BuildingMenu.For(Storage, permissions.Allows).Select(entry => entry.Type));
        Assert.Equal([BuildingCatalog.Well, BuildingCatalog.WaterSupply],
            BuildingMenu.For(Health, permissions.Allows).Select(entry => entry.Type));
        Assert.True(permissions.Allows(BuildingCatalog.Firehouse));
        Assert.False(BuildingMenu.IsOpen(Education, permissions.Allows));
    }

    [Fact]
    public void FifthMissionOpensEducationAndTradeWithItsLessons()
    {
        const int reeds = 22;
        var permissions = new Permissions(Scenario([6, 7]), new byte[26], mission: 4,
            resources: new CityResources(new HashSet<int> { reeds }, _ => false));
        Assert.False(BuildingMenu.IsOpen(Education, permissions.Allows) || permissions.Allows(BuildingCatalog.PapyrusMaker) || permissions.CanTrade);
        Assert.True(permissions.WillAllow(BuildingCatalog.ReedGatherer));

        permissions.Give(Lesson.Education);
        Assert.True(BuildingMenu.IsOpen(Education, permissions.Allows) && permissions.Allows(BuildingCatalog.PapyrusMaker) && permissions.Allows(BuildingCatalog.ReedGatherer));
        Assert.False(permissions.CanTrade);
        permissions.Give(Lesson.Trade);
        Assert.True(permissions.CanTrade);
    }

    [Fact]
    public void MonumentsNeedTheirLessonAndAScenarioThatAsksForThem()
    {
        var scenario = Scenario([6, 7]);
        Array.Resize(ref scenario, 1300);
        Assert.False(new Permissions(scenario, new byte[26], mission: 5).Allows(BuildingCatalog.Monument));

        BitConverter.TryWriteBytes(scenario.AsSpan(1288), (short)Mastaba.Small.Number);
        var permissions = new Permissions(scenario, new byte[26], mission: 4);
        Assert.False(permissions.Allows(BuildingCatalog.Monument) || permissions.Allows(BuildingCatalog.BricklayersGuild));
        permissions.Give(Lesson.Monuments);
        Assert.True(permissions.Allows(BuildingCatalog.Monument) && permissions.Allows(BuildingCatalog.BricklayersGuild));
    }

    [Fact]
    public void EachFortHasItsPermission()
    {
        var permissions = With(new byte[26], 36, 37, 38);
        Assert.True(permissions.Allows(BuildingCatalog.Recruiter) && permissions.Allows(Forts.Infantry) && permissions.Allows(Forts.Archers));
        Assert.False(permissions.Allows(Forts.Charioteers) || permissions.Allows(BuildingCatalog.Weaponsmith));
    }
}
