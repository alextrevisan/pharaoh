using Pharaoh.Core.GameData;
using Xunit;

public class PermissionsTests
{
    private const int Education = 8, Storage = 5, Health = 9, Municipal = 10;

    private static Permissions With(byte[] lessons, params int[] flags)
    {
        var scenario = new byte[1592];
        foreach (int flag in flags) scenario[1032 + flag * 2] = 1;
        return new Permissions(scenario, lessons);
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
}
