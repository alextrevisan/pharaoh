using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

/// <summary>What the panel of a place looks like: its height, its title and its texts.</summary>
public class PanelsTests
{
    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    public PanelsTests() => (_city, _life, _construction) = Village();

    private Report Of(int type)
    {
        Assert.Equal(BuildResult.Done, Place(_construction, type, 21, 12));
        return _life.Records.ReportOn(21, 12);
    }

    [Theory]
    [InlineData(BuildingCatalog.Police, 256)]
    [InlineData(BuildingCatalog.Granary, 288)]
    [InlineData(BuildingCatalog.StorageYard, 352)]
    [InlineData(BuildingCatalog.Well, 224)]
    public void EachKindHasItsHeight(int type, int height) => Assert.Equal(height, Of(type).Height);

    [Theory]
    [InlineData(BuildingCatalog.PapyrusMaker, new[] { 40, 60, 86 }, false)]
    [InlineData(BuildingCatalog.StonemasonsGuild, new[] { 86 }, false)]
    [InlineData(BuildingCatalog.ArtisansGuild, new[] { 60, 60, 86 }, false)] // the two materials are side by side
    [InlineData(BuildingCatalog.Police, new[] { 56, 104, 119 }, false)]
    public void EachTextHasItsRow(int type, int[] rows, bool isDescribed)
    {
        var report = Of(type);
        Assert.Equal(rows, report.Rows);
        Assert.Equal(rows.Length, report.Text.Count);
        Assert.Equal(isDescribed, report.Below.Count > 0);
    }

    [Fact]
    public void MinesHaveADescriptionUnderTheirWorkers()
    {
        Assert.Equal(BuildResult.Done, Place(_construction, BuildingCatalog.GoldMine, 5, 8));
        var report = _life.Records.ReportOn(5, 8);
        Assert.Equal([44, 70], report.Rows);
        Assert.Equal([new GameTextLine(162, 1)], report.Below.Single().Parts);
        Assert.Equal(113, report.BelowFrom);
    }

    /// <summary>The panels of the shore are too short for a text under the workers.</summary>
    [Theory]
    [InlineData(BuildingCatalog.Dock, new[] { 56 })]
    [InlineData(BuildingCatalog.FishingWharf, new[] { 56 })]
    [InlineData(BuildingCatalog.Shipwright, new[] { 44, 86 })]
    [InlineData(BuildingCatalog.TransportWharf, new[] { 76 })]
    [InlineData(BuildingCatalog.WarshipWharf, new[] { 76 })]
    public void PanelsOfTheShoreHaveEverythingOverTheWorkers(int type, int[] rows)
    {
        var building = _city.NewBuilding()!.Value;
        building.Create(type, 21, 12, 2, _city.Map);
        _city.SetBuildingAt(21, 12, building.Id);
        var report = Reports.About(new CityScene(_city, BuildingModels.Parse($"{type},Shore,{{,50,0,0,0,0,10,0,0,0,0,}}\n"), new Random(1)), 21, 12, []);
        Assert.Equal((256, rows.Length), (report.Height, report.Text.Count));
        Assert.Equal(rows, report.Rows);
        Assert.Empty(report.Below);
    }

    [Fact]
    public void RubbleTellsWhatItWas()
    {
        Of(BuildingCatalog.Police);
        var fires = new Fires(new CityScene(_city, CityModels, new Random(1)), null!);
        fires.Raze(_city.Building(_city.BuildingAt(21, 12)));
        var report = _life.Records.ReportOn(21, 12);
        Assert.Equal((new GameTextLine(140, 0), 256), (report.Title, report.Height));
        Assert.Equal([new GameTextLine(41, BuildingCatalog.Police), new GameTextLine(140, 1)], report.Below.Select(line => line.Parts.Single()));
    }

    [Fact]
    public void GardensTellWhatTheyAreFor()
    {
        var report = Of(BuildingCatalog.Garden);
        Assert.Equal((new GameTextLine(79, 0), 256), (report.Title, report.Height));
        Assert.Equal([new GameTextLine(79, 1)], report.Below[0].Parts);
        Assert.Empty(report.Inset);
    }

    [Theory]
    [InlineData(BuildingCatalog.FirstTemple + 4, 96, 0, 4)]
    [InlineData(BuildingCatalog.FirstShrine + 2, 161, 4, 2)]
    public void TemplesShowTheirGod(int type, int section, int line, int god)
    {
        var report = Of(type);
        for (int i = 0; i < SavedCity.StepsPerDay; i++) _life.Advance(); // it finds its road
        report = _life.Records.ReportOn(21, 12);
        Assert.Equal((god, new GameTextLine(section, line)), (report.God, report.Title));
        Assert.Empty(report.Text);
    }

    [Fact]
    public void ShrinesNeedARoadWithinTwoCells()
    {
        _city.Population = 1000;
        const int shrine = BuildingCatalog.FirstShrine + 2;
        Assert.Equal(BuildResult.NoRoad, Place(_construction, shrine, 24, 14));
        Assert.Equal(0, Gods.CoverageOf(_city, 2));
        Assert.Null(_life.Records.ReportOn(24, 14).God);
        Assert.Equal(BuildResult.Done, Place(_construction, shrine, 22, 14));
        Assert.True(Gods.CoverageOf(_city, 2) > 0);
        Assert.Equal(2, _life.Records.ReportOn(22, 14).God);
    }

    /// <summary>Each place that keeps money tells its own part of the treasury.</summary>
    [Fact]
    public void VaultsTellWhatTheyHold()
    {
        Of(BuildingCatalog.TaxCollector);
        var office = _city.Buildings().Single(b => b.Type == BuildingCatalog.TaxCollector);
        foreach (var (amount, word) in new[] { (146, 1), (1, 0) })
        {
            office.Money = amount;
            Assert.Equal([new GameTextLine(106, 2), amount, new GameTextLine(8, word)], _life.Records.ReportOn(21, 12).Vault!.Parts);
        }
    }

    [Fact]
    public void PoliceTellOfTheTheftsOfTheYear()
    {
        _city.CountRobbery(40);
        var thefts = Of(BuildingCatalog.Police).Text[^2];
        Assert.Equal([1, new GameTextLine(88, 10)], thefts.Parts);
        _city.TurnYearOfRobberies();
        Assert.Equal(0, _city.RecentRobberies);
    }
}
