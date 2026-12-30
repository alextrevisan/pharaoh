using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

/// <summary>What the temple complex of each god does for the city, by itself, with an altar (1) or with an oracle (2).</summary>
public class BlessingsOfComplexTests
{
    private const int Osiris = 0, Ra = 1, Ptah = 2, Seth = 3, Bast = 4, Altar = 1, Oracle = 2, Both = 3;

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    public BlessingsOfComplexTests() => (_city, _life, _construction) = CityLifeTests.Village();

    private Building Build(int god, int upgrades = 0)
    {
        var hall = _city.NewBuilding()!.Value;
        hall.Create(BuildingCatalog.FirstComplex + god, 30, 30, 3, _city.Map);
        hall.Altars = (byte)upgrades;
        return hall;
    }

    [Theory]
    [InlineData(Bast, 0, 20)]
    [InlineData(Osiris, 0, 25)]
    [InlineData(Osiris, Altar, 20)]
    [InlineData(Osiris, Oracle, 25)]
    [InlineData(Osiris, Both, 20)]
    [InlineData(Ra, Both, 25)]
    public void PeopleEatLess(int god, int upgrades, int share)
    {
        Build(god, upgrades);
        Assert.Equal(share, TempleComplexes.FoodShare(_city));
    }

    [Theory]
    [InlineData(Osiris, Altar, false)]
    [InlineData(Osiris, Oracle, true)]
    [InlineData(Bast, Both, false)]
    public void TheOracleOfOsirisGivesGame(int god, int upgrades, bool gives)
    {
        Build(god, upgrades);
        Assert.Equal(gives, TempleComplexes.GivesGame(_city));
    }

    [Theory]
    [InlineData(0, BuildingCatalog.Weaver, true)]
    [InlineData(0, BuildingCatalog.GoldMine, true)]
    [InlineData(0, BuildingCatalog.StoneQuarry, false)]
    [InlineData(Altar, BuildingCatalog.StoneQuarry, true)]
    [InlineData(Altar, BuildingCatalog.Brickworks, true)]
    [InlineData(Oracle, BuildingCatalog.Brickworks, false)]
    [InlineData(Both, BuildingCatalog.Brewery, false)]
    public void PtahHelpsSomeMakers(int upgrades, int type, bool isHelped)
    {
        Assert.False(TempleComplexes.HelpsMaker(_city, type));
        Build(Ptah, upgrades);
        Assert.Equal(isHelped, TempleComplexes.HelpsMaker(_city, type));
    }

    [Theory]
    [InlineData(Ptah, Oracle, BuildingCatalog.ScribalSchool, 6)]
    [InlineData(Ptah, Altar, BuildingCatalog.ScribalSchool, 10)]
    [InlineData(Ptah, Oracle, BuildingCatalog.Mortuary, 10)]
    [InlineData(Seth, Altar, BuildingCatalog.Mortuary, 6)]
    public void PapyrusAndLinenLast(int god, int upgrades, int type, int used)
    {
        Build(god, upgrades);
        Assert.Equal(used, TempleComplexes.MaterialFor(_city, type, 10));
    }

    [Fact]
    public void TheOracleOfRaMakesWagesLookBetter()
    {
        Assert.Equal(30, _life.Records.ExpectedWages);
        Build(Ra, Oracle);
        Assert.Equal((28, 30), (_life.Records.ExpectedWages, _city.UsualWages));
    }

    [Fact]
    public void ServicesLastTwiceAsLongWithBast()
    {
        var house    = _city.Buildings().First(b => b.IsHouse);
        var services = new Services(new CityScene(_city, CityLifeTests.CityModels, new Random(1)), null!, null!);
        house.Water  = 50;
        for (int i = 0; i < 4; i++) services.Decay();
        Assert.Equal(46, house.Water);
        Build(Bast);
        for (int i = 0; i < 4; i++) services.Decay();
        Assert.Equal(44, house.Water);
    }

    [Theory]
    [InlineData(Ra, Altar, true)]
    [InlineData(Ra, Oracle, false)]
    [InlineData(Seth, Oracle, true)]
    [InlineData(Seth, Altar, false)]
    [InlineData(Bast, Both, false)]
    public void SomePriestsKeepThePeace(int god, int upgrades, bool areGuards)
    {
        Build(god, upgrades);
        Assert.Equal(areGuards, TempleComplexes.AreGuards(_city, god));
        Assert.False(TempleComplexes.AreGuards(_city, god == Ra ? Seth : Ra)); // those of the other gods do not
    }

    [Theory]
    [InlineData(BuildingCatalog.Apothecary, Services.Herbalist, 0, true)]
    [InlineData(BuildingCatalog.FirstTemple + Bast, Services.Priest, Altar, true)]
    [InlineData(BuildingCatalog.FirstTemple + Bast, Services.Priest, Oracle, false)]
    [InlineData(BuildingCatalog.FirstTemple + Ra, Services.Priest, Altar, false)]
    public void HealersEndThePlagueOfThoseTheyMeet(int from, int type, int upgrades, bool heals)
    {
        Build(Bast, upgrades);
        var scene = new CityScene(_city, CityLifeTests.CityModels, new Random(1));
        var home  = _city.NewBuilding()!.Value;
        home.Create(from, 25, 25, 1, _city.Map);
        var walking = new Walking(scene);
        var sick    = walking.Appear(Health.Plagued, (12, 10), (FigureAction)10)!.Value;
        var healer  = walking.Appear(type, (12, 10), FigureAction.Roaming)!.Value;
        healer.Building = home.Id;
        new Health(scene, walking).Meet(healer);
        Assert.Equal((!heals, true), (sick.InUse, healer.InUse));
    }
}
