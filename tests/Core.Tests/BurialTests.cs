using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;
using static CityLifeTests;

public class BurialTests
{
    private const int Needed = 1296, Sent = 1440;

    [Fact]
    public void TheTombsTakeWhatTheMissionAsksForFromTheYards()
    {
        var (start, _, _) = Village();
        var scenario = start.File[75];
        void Set(int at, int value) => BitConverter.TryWriteBytes(scenario.AsSpan(at), value);
        Set(Needed + Building.Beer * 4, 5);
        Set(Needed + BuildingCatalog.Bricks * 4, 9); // nobody is buried with bricks
        Set(852, 1); // a goal of monuments
        scenario[870] = 1;
        Set(896, 1);
        var city = SavedCity.From(start.File)!;
        var life = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city) { Rules = new TestRules { IsOccupied = life.Site.IsOccupied } };
        construction.Settled += life.Site.OnBuilt;
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 17, 22));
        var space = city.Buildings().First(b => b.Type == BuildingCatalog.StorageSpace);
        (space.Stored, space.Goods) = (Building.Beer, 350);

        city.Monument = 50;
        Assert.Equal([Building.Beer], city.Provisions.Asked);
        Assert.False(Victory.IsWon(city));
        Assert.Equal(3, life.Records.MostToBury(Building.Beer));
        Assert.True(life.Commands.Bury(Building.Beer, 9));
        Assert.Equal((3, 2, 50), (city.Provisions.Sent(Building.Beer), city.Provisions.Missing(Building.Beer), life.Records.StockOf(Building.Beer)));
        Assert.False(life.Commands.Bury(Building.Beer, 1));

        (space.Stored, space.Goods) = (Building.Beer, 400);
        Assert.True(life.Commands.Bury(Building.Beer, 4));
        Assert.Equal((5, 200), (BitConverter.ToInt32(scenario, Sent + Building.Beer * 4), life.Records.StockOf(Building.Beer)));
        Assert.True(city.Provisions.AreComplete);
        city.Monument = 50;
        Assert.True(Victory.IsWon(city));
    }

    [Theory]
    [InlineData(Building.Beer, 47, 9)]  // two points
    [InlineData(BuildingCatalog.Granite, 47, 6)] // stones weigh half
    public void WhatIsBuriedCountsInTheRating(int resource, int loads, int rating)
    {
        var (start, _, _) = Village();
        BitConverter.TryWriteBytes(start.File[75].AsSpan(Needed + resource * 4), 90);
        var city = SavedCity.From(start.File)!;
        city.Provisions.Add(resource, loads);
        var scene = new CityScene(city, CityModels, new Random(1));
        var monuments = Monuments.Of(scene, new Walking(scene), new Storage(scene));
        monuments.Rate();
        Assert.Equal(rating, city.Monument);
    }

    [Fact]
    public void AMonumentNobodyBeganHasNoProgress()
    {
        var (start, _, _) = Village();
        BitConverter.TryWriteBytes(start.File[75].AsSpan(1288), (short)Sphinx.Number);
        var life = new CityLife(SavedCity.From(start.File)!, CityModels, seed: 1);
        Assert.Equal([new MonumentStanding(Sphinx.Number, null, default)], life.Records.MonumentsAsked);
    }
}
