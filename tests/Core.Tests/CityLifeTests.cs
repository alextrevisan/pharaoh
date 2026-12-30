using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class CityLifeTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2;

    private static readonly BuildingModels Models = BuildingModels.Parse(
        "51,Scribal School,{,150,4,1,-1,4,10,0,0,0,0,}\n115,Hunting Lodge,{,20,-4,1,1,4,6,25,0,0,0,}\n70,Bazaar,{,40,-2,1,1,6,5,20,0,0,0,}\n71,Granary,{,250,-8,1,2,4,12,20,5,0,0,}\n"
        + "167,Firehouse,{,30,-2,1,1,2,6,2,0,0,100,}\n81,Engineers' Post,{,30,0,0,0,0,5,0,2,0,50,}\n"
        + "92,Well,{,5,1,1,-1,1,0,0,0,0,0,}\n180,Water Supply,{,50,4,1,-1,4,5,0,0,0,0,}\n10,Hut,{,10,-2,1,1,3,0,15,0,0,0,}\n"
        + "207,Small Obelisk,{,0,0,0,0,0,0,0,0,0,0,}\n208,Large Obelisk,{,0,0,0,0,0,0,0,0,0,0,}\n"
        + "House 1 - Small Hut,{,-99,-10,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n"
        + "House 2 - Large Hut,{,-12,-5,0,1,0,0,0,0,0,0,0,0,0,0,0,27,25,10,7,1,40,30,3.5,,}\n"
        + "House 3 - Small Shanty,{,-7,0,0,1,0,0,1,0,0,0,1,0,0,0,0,24,22,15,9,1,40,20,4.5,,}\n");

    internal static readonly BuildingModels CityModels = BuildingModels.Parse(
        "70,Bazaar,{,40,-2,1,1,6,5,20,0,0,0,}\n71,Granary,{,250,-8,1,2,4,12,20,5,0,0,}\n"
        + "161,Gold Mine,{,250,-16,2,3,6,12,0,0,0,0,}\n187,Small Palace,{,900,20,2,-4,4,20,0,0,0,0,}\n64,Temple,{,150,6,2,-2,6,8,0,0,0,0,}\n69,Temple Complex,{,2000,20,2,-4,6,50,0,10,0,0,}\n"
        + "36,Juggler School,{,50,2,1,-1,2,5,0,0,0,0,}\n31,Booth,{,50,2,1,-1,2,8,0,0,0,0,}\n"
        + "34,Conservatory,{,100,-3,1,1,3,8,0,0,0,0,}\n30,Bandstand,{,150,4,1,-1,4,12,0,0,0,0,}\n"
        + "195,Reed Gatherer,{,50,-2,1,1,2,8,10,0,0,0,}\n203,Papyrus Maker,{,100,-4,1,1,4,12,20,0,0,0,}\n72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n"
        + "86,Tax Collector,{,75,3,1,-1,3,6,0,0,0,0,}\n55,Police Station,{,100,-2,1,1,2,6,0,0,0,0,}\n"
        + "177,Carpenters Guild,{,50,-6,1,1,4,8,20,0,0,0,}\n179,Stonemasons Guild,{,150,-6,1,1,4,12,0,5,0,0,}\n"
        + "231,Artisans Guild,{,150,-6,1,1,4,20,10,10,0,0,}\n178,Bricklayers Guild,{,100,-6,1,1,4,10,10,10,0,0,}\n199,Work Camp,{,60,-3,1,1,3,20,0,0,0,0,}\n"
        + "180,Water Supply,{,30,0,0,0,0,5,0,0,0,0,}\n206,Physician,{,50,2,1,-1,2,8,0,0,0,0,}\n46,Apothecary,{,30,1,1,-1,1,5,0,0,0,0,}\n"
        + "207,Small Obelisk,{,0,0,0,0,0,0,0,0,0,0,}\n208,Large Obelisk,{,0,0,0,0,0,0,0,0,0,0,}\n"
        + "House 1 - Small Hut,{,-99,99,0,0,0,0,0,0,0,0,0,0,0,0,0,30,25,5,5,1,50,40,2.5,,}\n");

    /// <summary>The monuments of a city as the game has them.</summary>
    internal static Monuments MonumentsOf(CityScene scene, Walking walking, Storage storage)
    {
        var sleds = new Sleds(scene, walking, storage);
        var works = WorksByKind.Of(scene, walking, storage, sleds);
        return new Monuments(scene, walking, sleds, works.Pyramids, works.Others);
    }

    /// <summary>A city with people to work, and roads on column 20 besides row 10.</summary>
    internal static (SavedCity City, CityLife Life, Construction Construction) Village()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isOre = (x, y) == (4, 7), isRoad = y == 10 || x == 20;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isOre ? 563 : isRoad ? 1022 : 321));
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4),
                    (int)(isOre ? Terrain.Rock : isRoad ? Terrain.Road : Terrain.Groundwater));
            }
        var city = SavedCity.From(file)!;
        (city.Funds, city.Ratings.Health) = (5000, 50); // the health that maps start with
        city.Workforce.Wages = city.People[PeopleFact.UsualWages] = 30;
        city.People[PeopleFact.WagesLastYear] = 30 * CityClock.MonthsPerYear;
        var life         = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city);
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        construction.Preview(BuildTool.House, (8, 11), (19, 12));
        construction.Commit();
        for (int i = 0; i < 20 * CityClock.StepsPerDay; i++) life.Advance();
        return (city, life, construction);
    }

    internal static BuildResult Place(Construction construction, int type, int x, int y)
    {
        construction.Preview(Tool(type), (x, y), (x, y));
        return construction.Commit();
    }

    [Fact]
    public void TellsBeforehandWhereAClickBuilds()
    {
        var (_, _, construction) = Village();
        Assert.False(construction.MayBuild(Tool(BuildingCatalog.GoldMine), 12, 8));
        Assert.True(construction.MayBuild(Tool(BuildingCatalog.GoldMine), 5, 8));
        int right = 0;
        var wrong = new List<string>();
        // The pictures of obelisks and sun temples are only in the maps that ask for them.
        foreach (int type in Enumerable.Range(0, 256).Where(type => BuildingCatalog.Find(type) != null && !BuildingCatalog.IsGround(type) && Obelisk.OfType(type) == null && type != SunTemple.Type))
            for (int y = 1; y < 38; y += 3)
                for (int x = 1; x < 38; x += 3)
                {
                    bool may = construction.MayBuild(Tool(type), x, y);
                    construction.Preview(Tool(type), (x, y), (x, y));
                    if (may != construction.Previewed.Count > 0) wrong.Add($"{type}: {may}");
                    construction.Cancel();
                    if (may) right++;
                }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong.Distinct()));
        Assert.True(right > 100);
    }

    [Fact]
    public void GoldMineFeedsTheTreasury()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.WrongSite, Place(construction, BuildingCatalog.GoldMine, 12, 8));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.GoldMine, 5, 8));
        for (int i = 0; i < 60 * CityClock.StepsPerDay; i++) life.Advance();
        Assert.Equal(0, city.GoldMined); // there is nowhere to take it

        Assert.Equal(BuildResult.Done, Place(construction, 187, 10, 6));
        int funds = city.Funds;
        for (int i = 0; i < 16 * 8 * CityClock.StepsPerDay; i++) life.Advance();
        Assert.True(city.GoldMined >= 200, $"only {city.GoldMined}");
        Assert.InRange(city.Funds, funds + city.GoldMined - 8 * 20, funds + city.GoldMined - 8);
    }

    [Fact]
    public void BoothGoesOverACrossingAndGivesTheRoadsBack()
    {
        var (city, _, construction) = Village();
        Assert.Equal(BuildResult.WrongSite, Place(construction, BuildingCatalog.Booth, 25, 10));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Booth, 20, 10));
        int id = city.BuildingAt(20, 10);
        Assert.True(id != 0 && city.BuildingAt(21, 11) == id && city.BuildingAt(21, 10) == id && city.BuildingAt(20, 11) == id);
        Assert.True((city.Map.TerrainAt(20, 10) & Terrain.Road) != 0);

        construction.Preview(BuildTool.Clear, (20, 10), (20, 10));
        construction.Commit();
        Assert.Equal(0, city.BuildingAt(21, 11));
        Assert.Equal(Terrain.Road, city.Map.TerrainAt(20, 10));
        Assert.Equal(Terrain.Road, city.Map.TerrainAt(21, 10));
        Assert.Equal(Terrain.Groundwater, city.Map.TerrainAt(21, 11));
    }

    [Fact]
    public void JugglersAndPriestsServeTheHouses()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Booth, 20, 10));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.JugglerSchool, 16, 8));
        Assert.Equal(BuildResult.Done, Place(construction, 64, 11, 7));
        for (int i = 0; i < 60 * CityClock.StepsPerDay; i++) life.Advance();
        var houses = city.Buildings().Where(b => b.IsHouse).ToArray();
        Assert.Contains(houses, house => house.Gods == 1);
        Assert.Contains(houses, house => house.Entertainment >= 10);
    }

    private static void Pass(CityLife life, int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) life.Advance();
    }

    [Fact]
    public void TaxCollectorsNeedAPalace()
    {
        var (city, life, construction) = Village();
        city.Accounts.TaxRate = 25;
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.TaxCollector, 16, 8));
        Pass(life, 40);
        Assert.DoesNotContain(city.Buildings(), b => b.IsHouse && b.TaxCoverage > 0);
        Assert.Equal(0, city.Accounts.Registered);

        Assert.Equal(BuildResult.Done, Place(construction, 187, 10, 6));
        Pass(life, 60);
        Assert.Contains(city.Buildings(), b => b.IsHouse && b.TaxCoverage > 0);
        Assert.True(city.Accounts.Registered > 0);
        Assert.True(city.Accounts.ThisYear(Entry.Taxes) > 0);
    }

    [Fact]
    public void YearEndsWithTheTributeAndTheRatings()
    {
        var (city, life, _) = Village();
        city.Ratings.Kingdom = 50;
        city.Accounts.Add(Entry.Exports, 10000);
        Pass(life, 11 * 16);
        Assert.Equal(10000, city.Accounts.LastYear(Entry.Exports));
        Assert.Equal(0, city.Accounts.ThisYear(Entry.Exports));
        Assert.InRange(city.Accounts.TributeLastYear, 2000, 2500);
        Assert.Equal(city.Accounts.BalanceLastYear, city.Funds + city.Accounts.Spent - city.Accounts.Income);
        Assert.Equal(50, city.Ratings.Kingdom); // one less for the year, and one more for the profit
        Assert.Equal(0, city.Ratings.Culture);  // there are no temples
    }

    [Fact]
    public void ProfitBringsProsperityUpToWhatTheHousesAllow()
    {
        var (city, life, _) = Village();
        city.Accounts.Add(Entry.Exports, 10000);
        city.Accounts.TurnYear();
        city.Accounts.SetBalance(city.Funds);
        Pass(life, 2 * 16);
        // Profit and exports, against no work, no food and only huts.
        Assert.Equal(5 + 1 - 3 - 1 - 1, city.Ratings.Prosperity);
        city.Ratings.Prosperity = 50;
        Pass(life, 3 * 16);
        Assert.Equal(5, city.Ratings.Prosperity);
    }

    [Fact]
    public void KingdomGoesDownInAYearOfLoss()
    {
        var (city, life, _) = Village();
        city.Ratings.Kingdom = 50;
        Pass(life, 11 * 16);
        Assert.Equal(49, city.Ratings.Kingdom);
        Assert.Equal(0, city.Ratings.Prosperity);
    }

    /// <summary>Makes room beside the crossing of the village.</summary>
    private static BuildResult PlaceBandstand(Construction construction)
    {
        construction.Preview(BuildTool.Clear, (19, 11), (19, 12));
        construction.Commit();
        return Place(construction, BuildingCatalog.Bandstand, 19, 10);
    }

    [Fact]
    public void StagesMoveOnlyDuringTheirShows()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, PlaceBandstand(construction));
        var stages = city.Buildings().Where(b => Venues.Has(b.Type)).ToArray();
        var first  = stages[0];
        Assert.Empty(Moving());
        first.DaysOfMusic = 5;
        first.Workers     = 0;
        Assert.Empty(Moving()); // nobody opens it
        first.Workers = 8;
        Assert.Equal(stages[..2].Select(b => b.Id), Moving());
        (first.DaysOfMusic, first.DaysOfJugglers) = (0, 5);
        Assert.Equal([stages[2].Id], Moving());

        IEnumerable<int> Moving() =>
            life.View.MovingImages().Select(each => city.BuildingAt(each.At.X, each.At.Y)).Where(id => stages.Any(b => b.Id == id)).Distinct().Order();
    }

    [Fact]
    public void BandstandHasThreeStagesAndGoesAwayWhole()
    {
        var (city, _, construction) = Village();
        Assert.Equal(BuildResult.WrongSite, Place(construction, BuildingCatalog.Bandstand, 25, 10));
        Assert.Equal(BuildResult.Done, PlaceBandstand(construction));
        var stages = city.Buildings().Where(b => Venues.Has(b.Type)).ToArray();
        Assert.Equal([BuildingCatalog.Bandstand, BuildingCatalog.Bandstand, BuildingCatalog.Booth], stages.Select(b => b.Type));
        Assert.Equal([true, false, false], stages.Select(b => b.IsFirstStage));
        Assert.Equal((stages[1].Id, stages[2].Id), (stages[0].Next, stages[1].Next));
        Assert.Equal(stages[0].Id, city.BuildingAt(21, 11));
        Assert.True((city.Map.TerrainAt(21, 11) & Terrain.Garden) != 0);

        construction.Preview(BuildTool.Clear, (21, 12), (21, 12));
        construction.Commit();
        Assert.DoesNotContain(city.Buildings(), b => Venues.Has(b.Type));
        for (int i = 0; i < 9; i++)
        {
            var (x, y) = (19 + i % 3, 10 + i / 3);
            Assert.Equal(0, city.BuildingAt(x, y));
            Assert.Equal(y == 10 || x == 20 ? Terrain.Road : Terrain.Groundwater, city.Map.TerrainAt(x, y));
        }
    }

    /// <summary>A granary shows a pile for the first 600 of each food and one more for every 400, up to eight.</summary>
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 7 }, 7, 100)]
    [InlineData(new[] { 7 }, 7, 600)]
    [InlineData(new[] { 7, 7 }, 7, 601)]
    [InlineData(new[] { 7, 7, 7 }, 7, 1400)]
    [InlineData(new[] { 7, 7, 7, 7, 7, 7, 7, 7 }, 7, 3200)]
    [InlineData(new[] { 4, 7, 7 }, 7, 700, 4, 100)]
    [InlineData(new[] { 4, 4, 4, 4, 6, 6, 7, 7 }, 7, 1001, 4, 1401, 6, 601)]
    public void GranaryShowsItsFood(int[] piles, params int[] stocks)
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Granary, 21, 6));
        var granary = city.Buildings().Single(b => b.Type == BuildingCatalog.Granary);
        for (int i = 0; i < stocks.Length; i += 2) granary.AddToGranary(stocks[i], stocks[i + 1]);
        Assert.Equal(piles.Select(food => 2286 + food), life.View.VisiblePiles().SelectMany(shown => shown.Piles).Select(pile => pile.Image));
    }

    [Theory]
    [InlineData(BuildingCatalog.Granary, 12, 1, 6)]
    [InlineData(BuildingCatalog.StorageYard, 6, 11, 12)]
    public void CartMenOnlyGoToStoresWithAllTheirWorkers(int type, int staff, int resource, int y)
    {
        var (city, _, construction) = Village();
        MakeKnown(city, resource);
        Assert.Equal(BuildResult.Done, Place(construction, type, 21, y));
        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        var store   = city.Buildings().Single(b => b.Type == type);
        store.Workers = (short)(staff - 1);
        Assert.Equal((true, false), (storage.CanStore(store, resource), storage.CanReceive(store, resource)));
        store.Workers = (short)staff;
        Assert.True(storage.CanReceive(store, resource));
    }

    /// <summary>What a workplace shows changes with each load that it has, up to the last image.</summary>
    [Theory]
    [InlineData(BuildingCatalog.Potter, 0, 0)]
    [InlineData(BuildingCatalog.Potter, 50, 0, 1500)]
    [InlineData(BuildingCatalog.Potter, 200, 0, 1501)]
    [InlineData(BuildingCatalog.Potter, 500, 0, 1501)]
    [InlineData(BuildingCatalog.HuntingLodge, 300, 0, 1493)]
    [InlineData(BuildingCatalog.Brickworks, 100, 200, 1497, 1500)]
    [InlineData(BuildingCatalog.Recruiter, 0, 100, 1529)]
    [InlineData(BuildingCatalog.PaintMaker, 300, 0, 284)]
    [InlineData(BuildingCatalog.LampMaker, 100, 200, 280, 281)]
    [InlineData(BuildingCatalog.ArtisansGuild, 100, 0, 285)]
    public void WorkplacesShowTheirGoods(int type, int goods, int others, params int[] images)
    {
        var (city, _, _) = Village();
        var workplace = city.BuildingStore.New()!.Value;
        workplace.Create(type, 21, 6, 2, city.Map);
        (workplace.Goods, workplace.OtherGoods) = (goods, others);
        Assert.Equal(images, Piles.Of(workplace).Select(pile => pile.Image));
    }

    /// <summary>The window of a roadblock tells what it is for.</summary>
    [Fact]
    public void ARoadblockExplainsItself()
    {
        var (city, _, _) = Village();
        var block = city.BuildingStore.New()!.Value;
        block.Create(BuildingCatalog.Roadblock, 21, 6, 1, city.Map);
        city.BuildingStore.SetAt(21, 6, block.Id);
        var line = Assert.Single(Reports.About(new CityScene(city, new BuildingModels(), new Random(1)), 21, 6, []).Text);
        Assert.Equal(new GameTextLine(155, 1), line.Parts[0]);
    }

    /// <summary>Someone from the conservatory plays all the way to the stage, and whoever walks past houses finds workers for the place they left.</summary>
    [Fact]
    public void WhoeverPassesByServesTheHousesAndFindsWorkers()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Conservatory, 16, 7));
        var school = city.Buildings().Single(b => b.Type == BuildingCatalog.Conservatory);
        for (int i = 0; i < 20 * CityClock.StepsPerDay && school.Workers == 0; i++) life.Advance();
        var musician = city.FigureStore.New()!.Value;
        (musician.Type, musician.Action, musician.Building, musician.At) = (16, (FigureAction)10, school.Id, (12, 10));
        musician.Progress  = Figure.CellLength - 1;
        school.HousesFound = 10;
        int before = city.Buildings().Count(b => b is { IsHouse: true, Musicians: > 0 });
        life.Advance();
        Assert.Equal(0, before);
        Assert.Contains(city.Buildings(), b => b is { IsHouse: true, Musicians: > 0 });
        Assert.True(school.HousesFound > 10);
    }

    /// <summary>Most places are content with few houses, and those that send someone to the streets wait for them before looking for workers.</summary>
    [Theory]
    [InlineData(BuildingCatalog.Physician, 60, false, false)]
    [InlineData(BuildingCatalog.Physician, 40, false, true)]
    [InlineData(BuildingCatalog.Physician, 40, true, false)]
    [InlineData(BuildingCatalog.Granary, 90, false, true)]
    public void LooksForWorkersWhenItKnowsFewHouses(int type, int houses, bool isOut, bool looks)
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, Place(construction, type, 16, 10 - BuildingCatalog.Find(type)!.Size));
        var place = city.Buildings().Single(b => b.Type == type);
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        foreach (var figure in city.Figures().Where(f => f.Building == place.Id).ToArray()) city.FigureStore.Delete(figure);
        (place.Recruiter, place.Walker, place.HousesFound) = (0, 0, houses);
        if (isOut)
        {
            var someone = city.FigureStore.New()!.Value;
            (someone.Type, someone.Building) = (255, place.Id); // nobody that moves
            place.Walker = someone.Id;
        }
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        Assert.Equal(looks, place.Recruiter != 0);
    }

    [Fact]
    public void MusiciansAndHealersServeTheHouses()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, PlaceBandstand(construction));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Conservatory, 16, 7));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Physician, 14, 8));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Apothecary, 13, 9));
        // At any time, as a fire may take the houses: there are no firehouses.
        bool hasMusic = false, isCured = false, hasMedicine = false;
        for (int i = 0; i < 90 * CityClock.StepsPerDay; i++)
        {
            life.Advance();
            foreach (var house in city.Buildings().Where(b => b.IsHouse))
            {
                hasMusic    |= house.Musicians > 0 && house.Entertainment >= 20;
                isCured     |= house is { Physician: > 0, Health: 1 };
                hasMedicine |= house.Apothecary > 0;
            }
        }
        Assert.Equal((true, true, true), (hasMusic, isCured, hasMedicine));
        var stages = city.Buildings().Where(b => Venues.Has(b.Type)).ToArray();
        Assert.True(stages[0].Workers > 0);
        Assert.All(stages.Skip(1), stage => Assert.Equal(0, stage.Workers));
    }

    [Fact]
    public void RoadsArePavedWhereItIsPleasant()
    {
        var (city, life, construction) = Village();
        bool IsPaved(int x) => city.Map.ImageAt(x, 10)!.Value.Index == 957;
        construction.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Garden)!), (30, 11), (32, 12));
        construction.Commit();
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        Assert.True(IsPaved(31));
        Assert.False(IsPaved(25));
    }

    [Theory]
    [InlineData(false, 816, 1)]
    [InlineData(true, 829, 2)]
    public void ABazaarInAPleasantPlaceHasTwoTraders(bool isPleasant, int image, int traders)
    {
        var (city, life, construction) = Village();
        Place(construction, BuildingCatalog.Bazaar, 21, 12);
        if (isPleasant)
            foreach (var (from, to) in new[] { ((17, 11), (19, 16)), ((21, 14), (22, 16)), ((23, 11), (25, 16)), ((21, 11), (22, 11)) })
            {
                construction.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Garden)!), from, to);
                construction.Commit();
            }
        var bazaar = city.Buildings().Single(b => b.Type == BuildingCatalog.Bazaar);
        bazaar.AddToBazaar(Building.Pottery, 400);
        int most = 0;
        for (int i = 0; i < 24 * CityClock.StepsPerDay; i++)
        {
            life.Advance();
            most = Math.Max(most, city.Figures().Count(f => f.Type == Food.Trader));
        }
        Assert.Equal((image, traders), (city.Map.ImageAt(21, 12)!.Value.Index, most));
        Assert.Equal(BuildingCatalog.Bazaar, BuildingCatalog.DrawnWith(city.Map.ImageAt(21, 12))!.Type);
    }

    [Theory]
    [InlineData(29, 1344, 7)]
    [InlineData(30, 1346, 1)]
    public void FewPeopleWantToCarryWaterInUnpleasantPlaces(int pleasantness, int image, int days)
    {
        var (city, _, construction) = Village();
        Place(construction, BuildingCatalog.Bazaar, 21, 12);
        var supply = city.Buildings().Single(b => b.Type == BuildingCatalog.Bazaar);
        supply.Type = BuildingCatalog.WaterSupply;
        var scene = new CityScene(city, Models, new Random(1));
        supply.Workers = scene.Models[BuildingCatalog.WaterSupply].Employees;
        scene.Pleasantness[21, 12] = pleasantness;
        new Surroundings(scene).Dress(supply);
        Assert.Equal(image, city.Map.ImageAt(21, 12)!.Value.Index);
        Assert.Equal(days, Pace.Water.DaysFor(Services.StaffOf(scene, supply)));
    }

    [Fact]
    public void RubbleCanBeCleared()
    {
        Build(Tool(BuildingCatalog.Granary), (12, 6), (12, 6));
        var granary = Only(BuildingCatalog.Granary);
        granary.DamageRisk = 1001;
        for (int i = 0; i < 2 && _city.Buildings().Any(); i++)
        {
            granary.FireRisk = 0;
            Days(1);
        }
        Assert.Equal(Terrain.Rubble, _city.Map.TerrainAt(12, 6) & Terrain.Rubble);
        Build(BuildTool.Clear, (12, 6), (15, 9));
        Assert.True(_construction.IsFree(12, 6));
    }

    private readonly SavedCity _city;
    private readonly CityLife _life;
    private readonly Construction _construction;

    // A sand map with a road on row 10, and the entrance at its left end.
    public CityLifeTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)10);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + 321);
                file[8][cell] = CityMap.SingleCell;
                if (y == 10) BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)Terrain.Road);
            }
        _city         = SavedCity.From(file)!;
        (_city.Funds, _city.Ratings.Health) = (1000, 50);
        _life         = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.Site.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private void Build(BuildTool tool, (int, int) from, (int, int) to)
    {
        _construction.Preview(tool, from, to);
        _construction.Commit();
    }

    private void Days(int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) _life.Advance();
    }

    private int Houses => _city.Buildings().Count();

    /// <summary>Days without fires or ruins, as there is nobody to prevent them.</summary>
    private void SafeDays(int days)
    {
        for (int day = 0; day < days; day++)
        {
            Days(1);
            foreach (var building in _city.Buildings())
            {
                var safe = building;
                (safe.FireRisk, safe.DamageRisk) = (0, 0);
            }
        }
    }

    [Fact]
    public void FamilyWalksInAndTheLotBecomesAHouse()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Assert.Equal(1, Houses);
        Assert.Empty(_life.View.VisibleFigures());

        Days(2);
        Assert.Equal(0, _city.Population);
        Assert.Single(_life.View.VisibleFigures());

        Days(6);
        Assert.Equal(5, _city.Population);
        Assert.Empty(_life.View.VisibleFigures());
        Assert.True(HouseImages.Contains(_city.Map.ImageAt(12, 9)));
    }

    private static BuildTool Tool(int type) => BuildTool.For(BuildingCatalog.Find(type)!);
    private Building Only(int type) => _city.Buildings().Single(building => building.Type == type);

    [Fact]
    public void LotWhoseFamilyDiedOnTheWayGetsAnother()
    {
        Build(BuildTool.House, (8, 11), (8, 11));
        Figure Coming() => _city.Figures().Single(f => f.Type == Figure.Immigrant);
        for (int i = 0; i < 20 && _city.Figures().All(f => f.Type != Figure.Immigrant); i++) Days(1);
        _city.FigureStore.Delete(Coming()); // an enemy killed them

        for (int i = 0; i < 40 && _city.Population == 0; i++) Days(1);
        Assert.True(_city.Population > 0);
    }

    [Fact]
    public void RecruiterFindsHousesAndTheFirehouseGetsWorkers()
    {
        Build(BuildTool.House, (12, 9), (19, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        Assert.Equal((10, 9, 1), (Only(167).X, Only(167).Y, (int)Only(167).Size));

        Days(1);
        Assert.Equal((10, 10), Only(167).Road);
        Assert.Single(_life.View.VisibleFigures());
        Days(5);
        var firehouse = Only(167);
        Assert.InRange(firehouse.HousesFound, 5, 300);
        Assert.Equal((6, Sector.Infrastructure, 10000), (firehouse.Workers, firehouse.Sector, firehouse.ShareOfHouses));
        Assert.Equal(6, _city.Workforce.Employed);
        Assert.InRange(_city.Workforce.Total, 6, 40);

        Days(40);
        Assert.InRange(Only(167).HousesFound, 60, 300);
    }

    [Fact]
    public void WithASharedLaborPoolOnlyTheRoadMatters()
    {
        Build(BuildTool.House, (12, 9), (19, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        Build(Tool(BuildingCatalog.Granary), (6, 2), (6, 2)); // no road goes there
        var hasRecruiter = () => _city.Figures().Any(f => f.Type == Figure.Recruiter);
        Days(1);
        Assert.True(hasRecruiter());

        _life.SharesLabor = true;
        Days(2);

        Assert.False(hasRecruiter());
        Assert.Equal((0, 6), (Only(167).Recruiter, Only(167).Workers));
        Assert.Equal((0, 0), (Only(71).HousesFound, Only(71).Workers));

        _life.SharesLabor = false;
        Days(40);
        Assert.InRange(Only(167).HousesFound, 101, 300); // found again by those who walk past them
    }

    [Fact]
    public void WorkersAreSharedWhenThereAreFew()
    {
        Build(BuildTool.House, (12, 9), (15, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Granary), (6, 6), (6, 6));
        Build(Tool(BuildingCatalog.Bazaar), (4, 11), (4, 11));
        Days(20);
        Assert.InRange(_city.Workforce.Total, 1, 16);
        Assert.Equal(_city.Workforce.Total, Only(71).Workers + Only(70).Workers);
        Assert.Equal(_city.Workforce.Total, _city.Workforce.Employed);
    }

    [Fact]
    public void PeopleOfTheManorsDoNotWork()
    {
        const int manor = 14;
        Build(BuildTool.House, (12, 9), (15, 9));
        Build(Tool(BuildingCatalog.Granary), (6, 6), (6, 6));
        Days(25);
        int before = _city.Workforce.Total;
        Assert.True(before > 0);
        foreach (var each in _city.Buildings().Where(b => b.IsHouse))
        {
            var house = each;
            house.Level = manor;
        }
        while (_city.CurrentStep != 26) _life.Advance();
        Assert.Equal(0, _city.Workforce.Total);
    }

    [Fact]
    public void HouseWithAWellGoesUpALevelAndDownWithoutIt()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(10);
        Assert.Equal((10, 71), (Only(10).Type, ((GameTextLine)_life.Records.ReportOn(12, 9).Text[0].Parts[0]).Line));

        BitConverter.TryWriteBytes(_city.File[10].AsSpan(((8 + Border) * CityMap.GridSize + 14 + Border) * 4), (int)Terrain.Groundwater);
        var city = SavedCity.From(_city.File)!; // the map now has grass where the well goes
        var life = new CityLife(city, Models, seed: 1);
        var construction = new Construction(city.Map, Models, city);
        construction.Settled += life.Site.OnBuilt;
        construction.Preview(Tool(BuildingCatalog.Well), (14, 8), (14, 8));
        Assert.Equal(BuildResult.Done, construction.Commit());
        for (int i = 0; i < 2 * CityClock.StepsPerDay; i++) life.Advance();
        var house = city.Buildings().Single(b => b.IsHouse);
        Assert.Equal((11, 1, 2), (house.Type, house.Level, house.Room));

        construction.Preview(BuildTool.Clear, (14, 8), (14, 8));
        construction.Commit();
        for (int i = 0; i < 6 * CityClock.StepsPerDay; i++) life.Advance();
        house = city.Buildings().Single(b => b.IsHouse);
        Assert.Equal((10, 5), (house.Type, house.Population));
    }

    [Fact]
    public void MarshalsPatrolAndResetTheRiskOfFire()
    {
        Build(BuildTool.House, (12, 9), (15, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        foreach (var house in _city.Buildings().Where(b => b.IsHouse))
        {
            var changed = house;
            changed.FireRisk = 50;
        }
        Days(45); // out one way, and then the other
        Assert.All(_city.Buildings().Where(b => b.IsHouse && b.X < 14), house => Assert.True(house.FireRisk < 50));
        Assert.Equal(0, _city.Building(Only(167).Id).DaysSinceWalker);
    }

    [Fact]
    public void MeatGoesFromTheHuntToTheHouses()
    {
        Build(BuildTool.House, (8, 8), (19, 9));
        SafeDays(40);
        Build(Tool(BuildingCatalog.HuntingLodge), (4, 8), (4, 8));
        Build(Tool(BuildingCatalog.Granary), (4, 11), (4, 11));
        Build(Tool(BuildingCatalog.Bazaar), (12, 11), (12, 11));
        for (int i = 0; i < 3; i++) Animal((10 + i, 20));
        SafeDays(80);
        Assert.True(Only(BuildingCatalog.Bazaar).BazaarStock(8) > 0);
        Assert.DoesNotContain(_city.Buildings(), b => b.IsHouse && b.FoodStock(8) > 0); // nobody buys without water
        foreach (var house in _city.Buildings().Where(b => b.IsHouse))
        {
            var served = house;
            served.Water = 96;
        }
        SafeDays(40);
        Assert.Contains(_city.Buildings(), b => b.IsHouse && b.FoodStock(8) > 0);
        Assert.Equal(3, _city.Figures().Count(f => f.Type == 69));
        var granary = Only(BuildingCatalog.Granary);
        Assert.Equal(Food.GranaryCapacity, granary.GranarySpace + granary.GranaryStock(8));
    }

    [Fact]
    public void FourPeopleEatOneUnitAMonth()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(10);
        var house = Only(10);
        (house.Type, house.Level) = (12, 2);
        house.AddFood(8, 50);
        new Food(new CityScene(_city, Models, new Random(1)), null!, null!).Eat();
        Assert.Equal(49, house.FoodStock(8));
    }

    [Theory]
    [InlineData(Terrain.Groundwater)]
    [InlineData(Terrain.Groundwater | Terrain.Meadow)]
    [InlineData(Terrain.Floodplain)]
    public void GroundUnderAFallenOrBurntBuildingStaysAsItWas(Terrain ground)
    {
        Build(BuildTool.House, (12, 9), (13, 9));
        Days(10);
        var scene = new CityScene(_city, Models, new Random(1));
        foreach (var x in new[] { 12, 13 })
            scene.SetCell((x, 9), _city.Map.CellAt(x, 9) with { Terrain = Terrain.Building | ground });
        var fires = new Fires(scene, null!);
        fires.Raze(_city.Building(_city.BuildingAt(12, 9)));
        fires.Ignite(_city.Building(_city.BuildingAt(13, 9)));
        Assert.Equal(ground | Terrain.Rubble, _city.Map.TerrainAt(12, 9));
        Assert.Equal(ground | Terrain.Building, _city.Map.TerrainAt(13, 9));
        Assert.Equal((10, 10), (_city.Land.RuinAt(12, 9), _city.Land.RuinAt(13, 9)));
    }

    [Fact]
    public void FireLeavesRubbleAndTeachesAboutMarshals()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(10);
        var house = Only(10);
        house.FireRisk = 1000;
        for (int i = 0; i < 30 && _city.Population > 0; i++) Days(1);
        Assert.Equal(0, _city.Population);
        Assert.Equal(BuildingCatalog.BurningRuin, _city.Buildings().Single().Type);
        Assert.True(_city.Permissions.WasGiven(Lesson.Fire));
        Days(33);
        Assert.Equal((0, Terrain.Rubble), (Houses, _city.Map.TerrainAt(12, 9)));
    }

    [Fact]
    public void MarshalPutsOutAFireBeforeItBurnsOut()
    {
        Build(BuildTool.House, (12, 9), (19, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        Days(15);
        var house = _city.Building(_city.BuildingAt(14, 9));
        house.FireRisk = 1000;
        for (int i = 0; i < 40 * CityClock.StepsPerDay && _city.Buildings().All(b => b.Type != BuildingCatalog.BurningRuin); i++)
        {
            if (house.IsHouse) house.FireRisk = 1000; // whatever the marshals do
            _life.Advance();
        }
        Assert.Contains(_city.Buildings(), b => b.Type == BuildingCatalog.BurningRuin);
        Days(12);
        Assert.DoesNotContain(_city.Buildings(), b => b.Type == BuildingCatalog.BurningRuin);
    }

    [Fact]
    public void NeglectedBuildingFallsDown()
    {
        Build(Tool(BuildingCatalog.Granary), (10, 11), (10, 11));
        for (int day = 0; day < 201; day++)
        {
            Assert.Equal(day < 200, Houses > 0);
            Days(1);
            var granary = _city.Building(1);
            if (granary.InUse) granary.FireRisk = 0;
        }
        Assert.Equal((0, Terrain.Rubble), (Houses, _city.Map.TerrainAt(13, 14)));
        Assert.True(_city.Permissions.WasGiven(Lesson.Collapse));
    }

    private void Animal((int X, int Y) at)
    {
        var animal = _city.FigureStore.New()!.Value;
        (animal.Type, animal.Action, animal.Source, animal.Image) = (69, (FigureAction)18, at, 9148);
        animal.Fine = (at.X * Figure.CellLength, at.Y * Figure.CellLength);
        _city.FigureStore.Move(animal, at);
    }

    [Fact]
    public void ReportsSayWhatIsInTheCell()
    {
        Build(BuildTool.House, (12, 9), (15, 9));
        Days(20);
        Build(Tool(BuildingCatalog.Firehouse), (10, 9), (10, 9));
        Assert.Equal((70, 16), At(_life.Records.ReportOn(5, 10).Title));
        Assert.Equal(HelpTopics.Roads, _life.Records.ReportOn(5, 10).Help);
        Assert.Equal((70, 46), Told(_life.Records.ReportOn(5, 5).Below[0]));
        Assert.Equal((29, 0), At(_life.Records.ReportOn(12, 9).Title));
        var firehouse = _life.Records.ReportOn(10, 9);
        Assert.Equal(((28, 167), (164, 9), (164, 1)), (At(firehouse.Title), Told(Assert.Single(firehouse.Text)), Told(firehouse.Below[0])));
        Assert.Equal([0, new GameTextLine(8, 13), "(6", new GameTextLine(69, 0)], firehouse.Inset[0].Parts);

        static (int, int) At(GameTextLine line) => (line.Section, line.Line);
        static (int, int) Told(ReportLine line) => At((GameTextLine)line.Parts[0]);
    }

    [Fact]
    public void ReportsShowWhoIsNearTheCell()
    {
        Animal((5, 5));
        var animal = Assert.Single(_life.Records.ReportOn(6, 5).People);
        Assert.Equal((69, null), (animal.Type, animal.Name));
        Assert.Equal(new GameTextLine(64, 69), animal.Lines[0].Parts[0]);
        Assert.Empty(_life.Records.ReportOn(8, 5).People);
    }

    [Fact]
    public void ClearedBuildingLeavesNothingBehind()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(10);
        Build(Tool(BuildingCatalog.Bazaar), (6, 8), (6, 8));
        Days(2);
        Build(BuildTool.Clear, (7, 9), (7, 9));
        Days(1);
        Assert.Equal(1, Houses);
        Assert.Equal(0, _city.BuildingAt(6, 8));
        Assert.Empty(_life.View.VisibleFigures());
    }

    [Fact]
    public void LotsFarFromTheRoadVanish()
    {
        Build(BuildTool.House, (12, 13), (12, 13)); // three cells away
        Build(BuildTool.House, (20, 12), (20, 12)); // two away
        Days(5);
        Assert.Equal(1, Houses);
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(12, 13));
        Assert.False(_construction.CanUndo && _city.BuildingAt(20, 12) == 0);
    }

    [Fact]
    public void RoadCutOffFromTheEntryBringsNobody()
    {
        Build(BuildTool.Clear, (5, 10), (5, 10));
        Build(BuildTool.House, (3, 9), (3, 9));
        Assert.Equal(1, Houses);
        // It is possible to walk off the road, so the gap does not isolate.
        Days(6);
        Assert.Equal(5, _city.Population);
    }

    [Fact]
    public void FourHousesBecomeOneAndHoldTwenty()
    {
        Build(BuildTool.House, (8, 8), (9, 9));
        Assert.Equal(4, Houses);
        Days(60);
        Assert.Equal((1, 20), (Houses, _city.Population));
        Assert.Equal(new GameImage("Pharaoh_General", 752), _city.Map.ImageAt(9, 9));
        Assert.True(_city.Map.IsDrawn(8, 9));
        Assert.False(_city.Map.IsDrawn(8, 8));
    }

    [Fact]
    public void ClearingAnyCellOfAHouseRemovesAllOfItAndItsPeople()
    {
        Build(BuildTool.House, (8, 8), (9, 9));
        Days(60);
        Build(BuildTool.Clear, (9, 8), (9, 8));
        Assert.Equal((0, 0), (Houses, _city.Population));
        Assert.Equal(0, _city.BuildingAt(8, 9));
        Assert.Equal((Terrain)0, _city.Map.TerrainAt(8, 9));
    }

    [Fact]
    public void CancellingAClearKeepsTheHouseAndItsPeople()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Days(8);
        _construction.Preview(BuildTool.Clear, (12, 9), (12, 9));
        _construction.Cancel();
        Days(1);
        Assert.Equal((1, 5), (Houses, _city.Population));
        Assert.True(HouseImages.Contains(_city.Map.ImageAt(12, 9)));
    }

    [Fact]
    public void UndoneLotLosesItsFamily()
    {
        Build(BuildTool.House, (30, 9), (30, 9));
        Days(3);
        Assert.NotEmpty(_city.Figures());
        _construction.Undo();
        Days(1);
        Assert.Equal((0, 1000), (Houses, _city.Funds));
        Assert.Empty(_city.Figures());
    }

    // The original follows these lists and hangs if they are wrong.
    [Fact]
    public void EveryFigureIsListedOnceInTheCellItIsIn()
    {
        Build(BuildTool.House, (20, 8), (24, 9));
        for (int i = 0; i < 12 * CityClock.StepsPerDay; i++)
        {
            _life.Advance();
            var listed = from y in Enumerable.Range(0, Size)
                from x in Enumerable.Range(0, Size)
                from figure in _city.FiguresAt(x, y)
                select (figure.Id, figure.At == (x, y));
            Assert.Equal(_city.Figures().Select(figure => (figure.Id, true)), listed.Order());
        }
        Assert.True(_city.Population > 0);
    }

    [Fact]
    public void OccupiedLotCannotBeUndone()
    {
        Build(BuildTool.House, (12, 9), (12, 9));
        Assert.True(_construction.CanUndo);
        Days(8);
        Assert.False(_construction.CanUndo);
    }

    [Fact]
    public void FamilyOnTheWayContinuesAfterSavingAndLoading()
    {
        Build(BuildTool.House, (30, 9), (30, 9));
        Days(4);
        string path = Path.GetTempFileName();
        try
        {
            _city.Save(path);
            var city = SavedCity.Load(path)!;
            var life = new CityLife(city, Models, seed: 1);
            Assert.Equal(_life.View.VisibleFigures().Single(), life.View.VisibleFigures().Single());
            for (int i = 0; i < 12 * CityClock.StepsPerDay; i++) life.Advance();
            Assert.Equal(5, city.Population);
        }
        finally { File.Delete(path); }
    }

    private const int LowReeds = 720, GrownReeds = 800;

    /// <summary>The village with a marsh below the road, of 9 cells with grown reeds.</summary>
    internal static (SavedCity City, CityLife Life, Construction Construction) MarshVillage()
    {
        var (city, _, _) = Village();
        for (int y = 24; y < 27; y++)
            for (int x = 23; x < 26; x++)
            {
                city.Map.SetCell(x, y, new CityCell(city.Map.NumberOf(new GameImage("Pharaoh_Terrain", GrownReeds)), CityMap.SingleCell, Terrain.Marsh));
                city.Land.SetGrowth(x, y, Gathering.Grown);
            }
        var life         = new CityLife(city, CityModels, seed: 1);
        var construction = new Construction(city.Map, CityModels, city);
        construction.Settled += life.Site.OnBuilt;
        life.Changed         += construction.Forget;
        return (city, life, construction);
    }

    [Fact]
    public void GatherersBringReedsFromTheMarsh()
    {
        var (city, life, construction) = MarshVillage();
        Assert.Equal(BuildResult.WrongSite, Place(construction, BuildingCatalog.ReedGatherer, 21, 15));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.ReedGatherer, 21, 23));
        int cut = 0, mostOut = 0;
        life.Changed += cells => cut += cells.Count(at => city.Map.ImageAt(at.X, at.Y)!.Value.Index is >= LowReeds and < LowReeds + 8);
        for (int i = 0; i < 40 * CityClock.StepsPerDay; i++)
        {
            life.Advance();
            mostOut = Math.Max(mostOut, city.Figures().Count(figure => figure.Type == Crop.Reeds.Gatherer));
        }
        var house = city.Buildings().Single(b => b.Type == BuildingCatalog.ReedGatherer);
        Assert.InRange(cut, 1, 9);
        Assert.InRange(mostOut, 1, 5);
        // One load went out with the man, who has nowhere to take it. The rest waits.
        Assert.True(house.Goods + Carts.Load >= (cut - mostOut) * Crop.Reeds.Load, $"{house.Goods} from {cut}");
        Assert.Equal(22, city.Figure(house.Walker).Resource);
    }

    [Fact]
    public void WalkersComeBackToTheFirstRoadAroundTheBuilding()
    {
        // Between two parallel streets joined at the ends, it leaves by one and has to go around to come back by the other.
        var (city, life, construction) = Village();
        construction.Preview(BuildTool.Road, (20, 5), (28, 5));
        construction.Commit();
        construction.Preview(BuildTool.Road, (28, 5), (28, 10));
        construction.Commit();
        construction.Preview(BuildTool.Road, (22, 7), (22, 9));
        construction.Commit();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Firehouse, 23, 6));
        var scene   = new CityScene(city, CityModels, new Random(1));
        var walking = new Walking(scene);
        var post    = city.Buildings().Single(b => b.Type == BuildingCatalog.Firehouse);
        post.Road   = (22, 7);
        var walker  = walking.Appear(10, post.Road, FigureAction.Roaming)!.Value;
        walking.StartRoaming(walker, post, 200);

        for (int step = 0; step < 5000 && walking.Patrol(walker, post, FigureAction.Roaming); step++)
        {
        }
        Assert.Equal((22, 5), walker.At); // the north corner, and not where it left from
    }

    // Roadblocks beside the door, two in a row, at a corner and where a street leaves the block do not change it.
    [Theory]
    [InlineData]
    [InlineData(24, 10, 26, 10)]
    [InlineData(28, 16, 29, 16)]
    [InlineData(32, 16)]
    [InlineData(20, 10, 20, 16)]
    public void AForcedWaterCarrierGoesAroundTheWholeBlockEachTime(params int[] roadblocks)
    {
        // A block of 12 by 6 cells with a street that leaves it, where wanderers would get lost.
        var (city, life, construction) = Village();
        foreach (var (from, to) in new[] { ((20, 16), (32, 16)), ((32, 10), (32, 16)) })
        {
            construction.Preview(BuildTool.Road, from, to);
            construction.Commit();
        }
        foreach (var block in roadblocks.Chunk(2)) Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Roadblock, block[0], block[1]));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WaterSupply, 25, 11));
        var supply  = city.Buildings().Single(b => b.Type == BuildingCatalog.WaterSupply);
        var walking = new Walking(new CityScene(city, CityModels, new Random(1)));
        var around  = new HashSet<(int, int)>(Enumerable.Range(20, 13).SelectMany(x => new[] { (x, 10), (x, 16) }).Concat(Enumerable.Range(10, 7).SelectMany(y => new[] { (20, y), (32, y) })));
        var firsts  = new HashSet<(int, int)>();
        supply.Road = (25, 10);
        for (int time = 0; time < 2; time++)
        {
            var carrier = walking.Appear(87, supply.Road, FigureAction.Roaming)!.Value;
            walking.StartCircuit(carrier, supply);
            var seen = new List<(int, int)>();
            while (walking.Patrol(carrier, supply, FigureAction.Roaming))
                if (seen.Count == 0 || seen[^1] != carrier.At) seen.Add(carrier.At);
            Assert.Equal(around, seen.ToHashSet());
            Assert.Equal(around.Count + 1, seen.Count); // each cell once, and the first one again
            firsts.Add(seen[1]);
        }
        Assert.Equal(2, firsts.Count); // to one side and then to the other
    }

    // A street goes into the block, and one of the roadblocks closes it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AForcedWalkerDoesNotEnterAStreetClosedByARoadblock(bool isClosed)
    {
        var (city, _, construction) = Village();
        foreach (var (from, to) in new[] { ((20, 16), (32, 16)), ((32, 10), (32, 16)), ((29, 10), (29, 14)) })
        {
            construction.Preview(BuildTool.Road, from, to);
            construction.Commit();
        }
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Roadblock, 24, 16)); // on the way around
        if (isClosed) Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Roadblock, 29, 12));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WaterSupply, 25, 11));
        var supply  = city.Buildings().Single(b => b.Type == BuildingCatalog.WaterSupply);
        var walking = new Walking(new CityScene(city, CityModels, new Random(1)));
        supply.Road = (25, 10);
        for (int time = 0; time < 2; time++)
        {
            var carrier = walking.Appear(87, supply.Road, FigureAction.Roaming)!.Value;
            walking.StartCircuit(carrier, supply);
            var seen = new HashSet<(int, int)>();
            while (walking.Patrol(carrier, supply, FigureAction.Roaming)) seen.Add(carrier.At);
            Assert.Contains((24, 16), seen);
            Assert.Contains((20, 13), seen);
            Assert.Contains((29, 11), seen);
            Assert.Equal(!isClosed, seen.Contains((29, 14)));
        }
    }

    // On a street with no way around, the roadblocks at its ends keep who serves it, and not who goes somewhere.
    [Fact]
    public void AForcedWalkerStaysBetweenTheRoadblocksOfItsStreet()
    {
        var (city, _, construction) = Village();
        construction.Preview(BuildTool.Road, (20, 20), (36, 20));
        construction.Commit();
        foreach (int x in new[] { 23, 32 }) Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Roadblock, x, 20));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.WaterSupply, 26, 21));
        var supply  = city.Buildings().Single(b => b.Type == BuildingCatalog.WaterSupply);
        var walking = new Walking(new CityScene(city, CityModels, new Random(1)));
        supply.Road = (26, 20);
        var carrier = walking.Appear(87, supply.Road, FigureAction.Roaming)!.Value;
        walking.StartCircuit(carrier, supply);
        var seen = new HashSet<(int, int)>();
        while (walking.Patrol(carrier, supply, FigureAction.Roaming)) seen.Add(carrier.At);
        Assert.Equal(Enumerable.Range(24, 8).Select(x => (x, 20)), seen.Order());

        var cart = walking.Appear(87, (26, 20), FigureAction.Roaming)!.Value;
        Assert.True(walking.Head(cart, (35, 20), onRoads: true));
        while (walking.Walk(cart)) { }
        Assert.Equal((35, 20), cart.At);
    }

    [Theory]
    [InlineData(BuildingCatalog.WaterSupply, false)]
    [InlineData(BuildingCatalog.WaterSupply, true)]
    [InlineData(BuildingCatalog.Physician, false)]
    [InlineData(BuildingCatalog.Physician, true)]
    [InlineData(BuildingCatalog.Bazaar, false)]
    [InlineData(BuildingCatalog.Bazaar, true)]
    public void WalkersAreForcedOnlyWhenThePlayerWants(int type, bool isForced)
    {
        var (city, life, construction) = Village();
        life.ForcesWalkers = isForced;
        Assert.Equal(BuildResult.Done, Place(construction, type, 22, 11));
        var place = city.Buildings().Single(b => b.Type == type);
        if (type == BuildingCatalog.Bazaar) place.AddToBazaar(Building.Pottery, 400);
        var walkers = () => city.Figures().Where(f => f.Building == place.Id && f.Type is not Figure.Recruiter && f.LongestRoam > 0).ToArray();
        for (int step = 0; step < 100 * CityClock.StepsPerDay && walkers().Length == 0; step++) life.Advance();
        Assert.Equal(isForced, walkers().Single().LongestRoam > 640); // the longest of the others
    }

    [Fact]
    public void BuildingsOpenToTheLargestNetworkOfRoads()
    {
        var (city, life, construction) = Village();
        // The loose piece touches the north side, which comes first, and the street the south one.
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Granary, 21, 6));
        construction.Preview(BuildTool.Road, (22, 5), (22, 5));
        Assert.Equal(BuildResult.Done, construction.Commit());
        var granary = city.Buildings().Single(b => b.Type == BuildingCatalog.Granary);
        Assert.Equal((22, 5), Paths.RoadBeside(city.Map, granary.X, granary.Y, granary.Size));
        for (int step = 0; step < 51; step++) life.Advance();
        Assert.Equal(10, granary.Road.Y);
        Assert.Equal(1, Paths.RoadNetworks(city.Map)[22, 5]);
    }

    [Fact]
    public void WhatIsUnderTheMouseIsWhatIsBuilt()
    {
        var (city, _, construction) = Village();
        foreach (var (type, x, y) in new[]
                 {
                     (BuildingCatalog.StorageYard, 22, 11), (BuildingCatalog.Firehouse, 21, 9), (BuildingCatalog.Bazaar, 21, 16),
                     (BuildingCatalog.Booth, 20, 10), (BuildingCatalog.Roadblock, 25, 10),
                 })
        {
            var ghost = construction.GhostOf(BuildTool.For(BuildingCatalog.Find(type)!), x, y).ToArray();
            Assert.Equal(BuildResult.Done, Place(construction, type, x, y));
            foreach (var piece in ghost) Assert.Equal(piece.Image, city.Map.ImageAt(x + piece.X, y + piece.Y));
            Assert.Equal(ghost.Sum(piece => piece.Size * piece.Size), Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(type)!), x, y).Count());
        }
        Assert.Equal(Floodplain.Farmyard(isIrrigated: false), construction.GhostOf(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.GrainFarm)!), 5, 5).Single().Image);
    }

    [Fact]
    public void WanderersTurnBackAtARoadblock()
    {
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.WrongSite, Place(construction, BuildingCatalog.Roadblock, 24, 8));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Roadblock, 24, 10));
        var block = city.Buildings().Single(b => b.Type == BuildingCatalog.Roadblock);
        Assert.Equal(Terrain.Building | Terrain.Road, city.Map.TerrainAt(24, 10));
        Assert.Equal(815, city.Map.ImageAt(24, 10)!.Value.Index);
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Firehouse, 22, 9));
        var walking = new Walking(new CityScene(city, CityModels, new Random(1)));
        var post    = city.Buildings().Single(b => b.Type == BuildingCatalog.Firehouse);
        for (int side = 0; side < 4; side++)
        {
            var walker = walking.Appear(10, (22, 10), FigureAction.Roaming)!.Value;
            walking.StartRoaming(walker, post, 640);
            while (walking.Roam(walker)) Assert.True(walker.At.X < 24);
        }

        // Those who know where they are going walk through, but no building opens to it.
        Assert.Equal(6, Paths.Find(city.Map, (22, 10), (28, 10), onRoads: true)!.Length);
        Assert.Null(Paths.RoadBeside(city.Map, 24, 9, 1));

        construction.Preview(BuildTool.Clear, (24, 10), (24, 10));
        construction.Commit();
        Assert.Equal(Terrain.Road, city.Map.TerrainAt(24, 10));
        Assert.False(block.InUse);
        Assert.True(Construction.IsPlainRoad(city.Map, (24, 10)));
    }

    [Fact]
    public void WalkersCrossTheStagesOfTheOriginal()
    {
        // The original stores no image under a stage in the middle of a road.
        var (city, _, _) = Village();
        var file = city.File;
        BitConverter.TryWriteBytes(file[7].AsSpan(((10 + Border) * CityMap.GridSize + 14 + Border) * 4), 0);
        var map = SavedCity.From(file)!.Map;
        Assert.False(map.IsInside(14, 10));
        Assert.Equal(6, Paths.Find(map, (11, 10), (17, 10), onRoads: true)!.Count());
    }

    [Fact]
    public void ShoalsJumpAndThenRest()
    {
        var (city, life, _) = Village();
        var shoal = city.FigureStore.New()!.Value;
        (shoal.Type, shoal.Image) = (Shoals.Shoal, 16248); // as in the files of the missions
        city.FigureStore.Move(shoal, (20, 20));
        life = new CityLife(city, CityModels, seed: 1);
        Assert.Equal(("SprAmbient", 165), life.View.VisibleFigures().Where(f => f.Id == shoal.Id).Select(f => (f.Archive, f.Image)).Single());
        life.Advance();
        Assert.Equal(15997, shoal.Image);
        for (int step = 0; step < 23; step++) life.Advance();
        Assert.Equal(16020, shoal.Image);
        int rest = 0;
        for (; shoal.Image == 16020; rest++) life.Advance();
        Assert.InRange(rest, 25, 124);
        Assert.Equal(15996, shoal.Image);
    }

    [Fact]
    public void NewYardsTakeWhatOtherCitiesSell()
    {
        const int bricks = 12, papyrus = 23;
        var (city, _, construction) = Village();
        MakeKnown(city, bricks);
        Place(construction, BuildingCatalog.StorageYard, 21, 12);
        var yard = city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        Assert.True(city.Accepts(yard, bricks));
        Assert.False(city.Accepts(yard, papyrus));
    }

    /// <summary>The village with two storage yards by the road, that take everything.</summary>
    private static (SavedCity City, CityLife Life, Storage Storage, Building First, Building Second) Yards()
    {
        var (city, life, construction) = Village();
        for (int resource = 1; resource < StorageOrders.Resources; resource++) MakeKnown(city, resource);
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 12));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 18));
        Pass(life, 20); // someone has to come to work
        var yards = city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();
        return (city, life, new Storage(new CityScene(city, CityModels, new Random(1))), yards[0], yards[1]);
    }

    internal static void MakeKnown(SavedCity city, int resource)
    {
        (city.File[50][0], city.File[50][2], city.File[50][42 + resource]) = (1, (byte)CityKind.EgyptianTrading, 1);
        city.File[114][resource * 4] = 25; // what it sells in a year
    }

    [Fact]
    public void OrdersLimitWhatAYardTakes()
    {
        const int bricks = 12;
        var (city, _, storage, yard, _) = Yards();
        var orders = city.OrdersOf(yard)!;
        Assert.Equal((StorageOrder.Accept, 3200, 3200), (orders[bricks], orders.LimitOf(bricks), storage.RoomFor(yard, bricks)));

        for (int i = 0; i < 5; i++) orders.ChangeLimit(bricks, -1);
        Assert.Equal(800, orders.LimitOf(bricks));
        Assert.Equal(800, storage.Add(yard, bricks, 1000));
        Assert.False(storage.CanStore(yard, bricks));
        orders.ChangeLimit(bricks, 1);
        Assert.Equal((true, 800), (storage.CanStore(yard, bricks), storage.RoomFor(yard, bricks)));

        orders.RefuseAll();
        Assert.False(storage.CanStore(yard, bricks));
        Assert.Equal(800, storage.StockOf(yard, bricks)); // what is there stays
    }

    [Fact]
    public void ClicksGoThroughTheOrders()
    {
        const int bricks = 12;
        var (city, _, _, yard, _) = Yards();
        var orders = city.OrdersOf(yard)!;
        var seen = new List<StorageOrder>();
        for (int i = 0; i < 4; i++)
        {
            orders.Advance(bricks, isBazaar: false);
            seen.Add(orders[bricks]);
        }
        Assert.Equal([StorageOrder.Get, StorageOrder.Empty, StorageOrder.Refuse, StorageOrder.Accept], seen);
        orders.Advance(bricks, isBazaar: true);
        Assert.Equal(StorageOrder.Refuse, orders[bricks]);
        orders.Advance(bricks, isBazaar: true);
        Assert.Equal(StorageOrder.Accept, orders[bricks]);
    }

    [Theory]
    [InlineData(StorageOrder.Empty, StorageOrder.Accept)]
    [InlineData(StorageOrder.Accept, StorageOrder.Get)]
    public void OrdersMoveGoodsBetweenYards(StorageOrder first, StorageOrder second)
    {
        const int bricks = 12;
        var (city, life, storage, from, to) = Yards();
        storage.Add(from, bricks, 700);
        (city.OrdersOf(from)![bricks], city.OrdersOf(to)![bricks]) = (first, second);
        for (int day = 0; day < 16 * 12 && storage.StockOf(to, bricks) < 700; day++)
        {
            Pass(life, 1);
            foreach (var each in city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0); // there are no marshals here
            }
        }
        Assert.Equal((0, 700), (storage.StockOf(from, bricks), storage.StockOf(to, bricks)));
    }

    [Fact]
    public void OneBuyerBringsManyGoodsWithBoysBehind()
    {
        const int beer = Building.Beer, pottery = Building.Pottery, linen = Building.Linen;
        var (city, life, construction) = Village();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 12));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 16));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.Bazaar, 21, 24));
        var yards   = city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();
        var bazaar  = city.Buildings().Single(b => b.Type == BuildingCatalog.Bazaar);
        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        Pass(life, 20);
        storage.Add(yards[0], beer, 300);
        storage.Add(yards[1], pottery, 800);
        storage.Add(yards[1], linen, 800); // nobody asked for it
        bazaar.SetDemand(beer, 10);
        bazaar.SetDemand(pottery, 10);

        int most = 0;
        for (int i = 0; i < 24 * CityClock.StepsPerDay && bazaar.BazaarStock(beer) * bazaar.BazaarStock(pottery) == 0; i++)
        {
            life.Advance();
            most = Math.Max(most, city.Figures().Count(f => f.Type == Food.Boy));
            Assert.True(city.Figures().Count(f => f.Type == Food.Buyer) <= 1);
        }
        for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
        Assert.Equal((300, 400, 0), (bazaar.BazaarStock(beer), bazaar.BazaarStock(pottery), bazaar.BazaarStock(linen)));
        Assert.Equal((7, 0), (most, city.Figures().Count(f => f.Type == Food.Boy)));
        Assert.Equal((0, 400, 800), (storage.StockOf(yards[0], beer), storage.StockOf(yards[1], pottery), storage.StockOf(yards[1], linen)));
    }

    [Fact]
    public void GranariesAndBazaarsFollowTheirOrders()
    {
        const int figs = 6, pottery = 13;
        var (city, life, construction) = Village();
        MakeKnown(city, figs);
        MakeKnown(city, pottery);
        var kinds = new[] { BuildingCatalog.Granary, BuildingCatalog.Bazaar };
        Assert.Equal(BuildResult.Done, Place(construction, kinds[0], 21, 12));
        Assert.Equal(BuildResult.Done, Place(construction, kinds[1], 21, 18));
        var (granary, bazaar) = (city.Buildings().Single(b => b.Type == kinds[0]), city.Buildings().Single(b => b.Type == kinds[1]));
        Assert.DoesNotContain(pottery, life.Commands.InstructionsAt(granary.X, granary.Y)!.Resources);
        Assert.Subset(life.Commands.InstructionsAt(bazaar.X, bazaar.Y)!.Resources.ToHashSet(), new HashSet<int> { figs, pottery });
        Assert.Null(life.Commands.InstructionsAt(8, 11)); // a house

        var storage = new Storage(new CityScene(city, CityModels, new Random(1)));
        for (int i = 0; i < 3; i++) city.OrdersOf(granary)!.ChangeLimit(figs, -1);
        Assert.Equal((800, 0), (storage.Add(granary, figs, 2000), storage.Add(granary, pottery, 100)));
        Assert.Equal((800, 2400), (granary.GranaryStock(figs), granary.GranarySpace));

        city.OrdersOf(bazaar)![figs] = StorageOrder.Refuse;
        SafeDays(60);
        Assert.Equal((800, 0), (granary.GranaryStock(figs), bazaar.BazaarStock(figs)));
        city.OrdersOf(bazaar)![figs] = StorageOrder.Accept;
        SafeDays(60);
        Assert.True(granary.GranaryStock(figs) < 800);

        void SafeDays(int days)
        {
            for (int day = 0; day < days; day++)
            {
                Pass(life, 1);
                foreach (var each in city.Buildings())
                {
                    var building = each;
                    (building.FireRisk, building.DamageRisk) = (0, 0); // there are no marshals here
                }
            }
        }
    }

    // The tiles are made when the map opens, from those that it has then and those that are foretold.
    [Fact]
    public void WhatIsCutHasAnImageReady()
    {
        var (city, life, _) = MarshVillage();
        var ready  = CityView.PlantImages.ToHashSet();
        var random = new Random(1);
        foreach (bool isGrown in new[] { true, false })
            for (int land = 0; land <= 100; land++) Assert.Contains(Woods.ImageFor(city.Map, land, (random.Next(40), random.Next(40)), isGrown), ready);

        city.Land.SetGrowth(23, 24, 0);
        var seen = new HashSet<GameImage>();
        life.Changed += cells => seen.UnionWith(cells.Where(at => (city.Map.TerrainAt(at.X, at.Y) & Terrain.Marsh) != 0).Select(at => city.Map.ImageAt(at.X, at.Y)!.Value));
        for (int i = 0; i < 3000 * CityClock.StepsPerDay && city.Land.GrowthAt(23, 24) < Gathering.Grown; i++) life.Advance();
        Assert.NotEmpty(seen);
        Assert.Subset(ready, seen);
    }

    [Fact]
    public void ReedsGrowBack()
    {
        var (city, life, _) = MarshVillage();
        city.Land.SetGrowth(23, 24, 0);
        for (int i = 0; i < 3 * CityClock.StepsPerDay; i++) life.Advance();
        Assert.InRange(city.Land.GrowthAt(23, 24), (byte)75, (byte)102);
        // It only stops when it gets exactly to the end, which may take several turns.
        for (int i = 0; i < 3000 * CityClock.StepsPerDay && city.Land.GrowthAt(23, 24) < Gathering.Grown; i++) life.Advance();
        Assert.Equal(Gathering.Grown, city.Land.GrowthAt(23, 24));
        Assert.InRange(city.Map.ImageAt(23, 24)!.Value.Index, GrownReeds, GrownReeds + 7);
    }

    [Fact]
    public void PapyrusMakersUseTheReedsAndFillTheYard()
    {
        var (city, life, construction) = MarshVillage();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.ReedGatherer, 21, 23));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.PapyrusMaker, 21, 17));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 12));
        city.RemoveOrders(city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard)); // the empty mission would let nothing in
        for (int day = 0; day < 16 * 6 && life.Records.StockOf(23) == 0; day++)
        {
            for (int i = 0; i < CityClock.StepsPerDay; i++) life.Advance();
            foreach (var each in city.Buildings())
            {
                var building = each;
                (building.FireRisk, building.DamageRisk) = (0, 0); // there are no marshals here
            }
        }
        Assert.Equal(100, life.Records.StockOf(23));
    }

    /// <summary>The number of what is needed does not matter: reeds would never go out while carpenters lack wood.</summary>
    [Fact]
    public void YardsSendFirstToTheWorkshopThatWasBuiltFirst()
    {
        const int wood = 20, reeds = 22;
        var (city, life, construction) = MarshVillage();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.PapyrusMaker, 21, 17));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.CarpentersGuild, 21, 15));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 12));
        Pass(life, 1); // finds the roads
        var yard = city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        city.RemoveOrders(yard);
        yard.Workers = CityModels[BuildingCatalog.StorageYard].Employees;
        var scene    = new CityScene(city, CityModels, new Random(1));
        var storage  = new Storage(scene);
        storage.Add(yard, wood, 400);
        storage.Add(yard, reeds, 400);

        new Industry(scene, new Walking(scene), storage).Send(yard);
        Assert.Equal((300, 400), (storage.StockOf(yard, reeds), storage.StockOf(yard, wood)));
    }

    [Theory]
    [InlineData(2, 160, 0)] // less than half of the 6 it should have
    [InlineData(3, 60, 60)]
    [InlineData(6, 160, 100)]
    public void YardsWithHalfTheirPeopleSendWhatThereIs(int workers, int stock, int sent)
    {
        const int reeds = 22;
        var (city, life, construction) = MarshVillage();
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.PapyrusMaker, 21, 17));
        Assert.Equal(BuildResult.Done, Place(construction, BuildingCatalog.StorageYard, 21, 12));
        Pass(life, 1); // finds the roads
        var scene   = new CityScene(city, CityModels, new Random(1));
        var storage = new Storage(scene);
        var yard    = city.Buildings().Single(b => b.Type == BuildingCatalog.StorageYard);
        city.RemoveOrders(yard); // the empty mission would let nothing in
        storage.Add(yard, reeds, stock);
        yard.Workers = workers;
        new Industry(scene, new Walking(scene), storage).Send(yard);
        Assert.Equal((sent, stock - sent), (city.Figures().Where(f => f.Type == Industry.YardMan).Sum(f => f.Amount), storage.StockOf(yard, reeds)));
    }

    [Fact]
    public void TeachersUsePapyrusAndEducateTheHouses()
    {
        Build(BuildTool.House, (12, 9), (24, 9));
        Days(20);
        Build(Tool(BuildingCatalog.ScribalSchool), (9, 8), (9, 8));
        var school = Only(BuildingCatalog.ScribalSchool);
        var house  = _city.Buildings().First(b => b.IsHouse);
        Teach(10);
        Assert.Equal(0, school.Walker); // there is no papyrus

        school.Goods = 25;
        Teach(10);
        Assert.Equal((15, 1), (school.Goods, (int)house.Education));

        void Teach(int days)
        {
            for (int day = 0; day < days; day++)
            {
                school.HousesFound = 300; // everyone knows it
                Days(1);
            }
        }
    }

    [Fact]
    public void WhoLeavesTheMapDoesNotStayInTheListOfTheCell()
    {
        var (village, _, _) = Village();
        BitConverter.TryWriteBytes(village.File[7].AsSpan(village.Map.GridCell(2, 3) * 4), 0);
        var city = SavedCity.From(village.File)!;
        Assert.False(city.Map.Contains(2, 3)); // on the grid, but out of the diamond
        var arrow = city.FigureStore.New()!.Value;
        city.FigureStore.Move(arrow, (2, 3));
        city.FigureStore.Delete(arrow);
        Assert.Empty(city.FiguresAt(2, 3));
    }

    [Fact]
    public void TangledListsOfTheCellsAreMadeAgainAndHealthyOnesAreLeftAlone()
    {
        var (city, _, _) = Village();
        var first  = city.FigureStore.New()!.Value;
        var second = city.FigureStore.New()!.Value;
        var aboard = city.FigureStore.New()!.Value;
        city.FigureStore.Move(first, (20, 20));
        city.FigureStore.Move(second, (20, 20));
        city.FigureStore.Move(aboard, (18, 20));
        (aboard.Type, aboard.Action) = (Army.Infantryman, Figure.Aboard);
        city.FigureStore.Lift(aboard);
        Assert.False(city.FigureStore.MendCells());

        first.Next = aboard.Id;
        Assert.True(city.FigureStore.MendCells());
        Assert.Equal([first.Id, second.Id], city.FiguresAt(20, 20).Select(f => f.Id));
        Assert.Empty(city.FiguresAt(18, 20));
        Assert.False(city.FigureStore.MendCells());
    }
}
