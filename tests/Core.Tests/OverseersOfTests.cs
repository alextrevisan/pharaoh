using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

/// <summary>The panel of a building offers a way to the overseers who know more about it.</summary>
public class OverseersOfTests
{
    private static readonly BuildingModels Models = BuildingModels.Parse(string.Concat(new[]
    {
        BuildingCatalog.Granary, BuildingCatalog.StorageYard, BuildingCatalog.Police, BuildingCatalog.TaxCollector, BuildingCatalog.Dentist,
        BuildingCatalog.FirstTemple, BuildingCatalog.Weaponsmith, BuildingCatalog.WorkCamp, BuildingCatalog.Potter,
    }.Select(type => $"{type},Workplace,{{,10,0,0,0,0,10,0,0,0,0,}}\n")));

    private readonly SavedCity _city;
    private readonly Construction _construction;

    public OverseersOfTests() => (_city, _, _construction) = Village();

    // What the mission asks for is read when the city starts.
    private IReadOnlyList<Overseer> Look(int x, int y) => new CityLife(SavedCity.From(_city.File)!, Models, seed: 1).Records.ReportOn(x, y).Overseers;

    private IReadOnlyList<Overseer> At(int type)
    {
        var building = _city.Buildings().First(b => b.Type == type);
        return Look(building.X, building.Y);
    }

    private Building Put(int type, bool hasStaff = true)
    {
        Assert.Equal(BuildResult.Done, Place(_construction, type, 21, 12));
        var building = _city.Buildings().First(b => b.Type == type);
        if (hasStaff) building.Workers = 100;
        return building;
    }

    private void AskFor(int monument) => BitConverter.TryWriteBytes(_city.File[75].AsSpan(1288), (short)monument);

    [Theory]
    [InlineData(BuildingCatalog.Granary, new[] { Overseer.Granaries })]
    [InlineData(BuildingCatalog.StorageYard, new[] { Overseer.Commerce })]
    [InlineData(BuildingCatalog.Police, new[] { Overseer.Chief })]
    [InlineData(BuildingCatalog.TaxCollector, new[] { Overseer.Ratings, Overseer.Treasury })]
    [InlineData(BuildingCatalog.Dentist, new[] { Overseer.Health })]
    [InlineData(BuildingCatalog.FirstTemple, new[] { Overseer.Temples })]
    [InlineData(BuildingCatalog.Weaponsmith, new[] { Overseer.Military, Overseer.Commerce })]
    public void EachKindHasItsOwn(int type, Overseer[] expected)
    {
        var building = Put(type);
        Assert.Equal(expected, At(type));
        building.Workers = 0; // now it also matters who works there
        Assert.Equal([Overseer.Workers, .. expected], At(type));
    }

    [Fact]
    public void MonumentsMatterToThoseWhoSupplyThem()
    {
        Put(BuildingCatalog.WorkCamp);
        Assert.Empty(At(BuildingCatalog.WorkCamp));
        AskFor(22); // an obelisk takes no peasants
        Assert.Empty(At(BuildingCatalog.WorkCamp));
        AskFor(18);
        Assert.Equal([Overseer.Monuments], At(BuildingCatalog.WorkCamp));
    }

    [Fact]
    public void BurialProvisionsMatterToWhoMakesThem()
    {
        Put(BuildingCatalog.Potter);
        Assert.Equal([Overseer.Commerce], At(BuildingCatalog.Potter));
        BitConverter.TryWriteBytes(_city.File[75].AsSpan(1296 + 13 * 4), 1200);
        Assert.Equal([Overseer.Commerce, Overseer.Monuments], At(BuildingCatalog.Potter));
    }

    [Fact]
    public void PlainLandHasNone() => Assert.Empty(Look(25, 15));
}
