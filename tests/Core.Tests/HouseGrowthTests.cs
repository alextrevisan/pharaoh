using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class HouseGrowthTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Pleasant = 50, Awful = -60;
    private const string Needs = "0,0,0,0,0,0,0,0,0,0,0,0,0";

    private readonly SavedCity _city;

    public HouseGrowthTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + 321);
                file[8][cell] = CityMap.SingleCell;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)Terrain.Groundwater);
            }
        _city = SavedCity.From(file)!;
    }

    /// <summary>Every level goes up at 10 and down at -50, and needs only what is given.</summary>
    private static BuildingModels Models(string needs = Needs) => BuildingModels.Parse(string.Concat(Enumerable.Range(1, 20)
        .Select(level => $"House {level},{{,-50,10,{needs},0,0,1,{(level > 18 ? 200 : level > 14 ? 100 : level > 10 ? 80 : 20)},1,0,0,}}\n")));

    private Building House(int x, int y, int level, int people, int desirability = Pleasant)
    {
        var scene = new CityScene(_city, Models(), new Random(1));
        var house = new HouseGrowth(scene).Create(x, y)!.Value;
        int size  = HouseGrowth.SizeOf(level);
        HouseGrowth.SetLevel(house, level);
        (house.Size, house.HouseSize, house.Population, house.Desirability) = ((byte)size, (byte)size, people, (sbyte)desirability);
        _city.Population += people;
        for (int i = 0; i < size * size; i++)
        {
            var at = (X: x + i % size, Y: y + i / size);
            _city.BuildingStore.SetAt(at.X, at.Y, house.Id);
            Ground(at.X, at.Y, Terrain.Building);
        }
        scene.ShowHouse(house);
        return house;
    }

    private void Ground(int x, int y, Terrain terrain) => _city.Map.SetCell(x, y, _city.Map.CellAt(x, y) with { Terrain = terrain });

    private void Evolve(int days = 1, BuildingModels? models = null)
    {
        var scene = new CityScene(_city, models ?? Models(), new Random(1));
        var evolution = new Evolution(scene, new HouseGrowth(scene));
        for (int i = 0; i < days; i++) evolution.Update();
    }

    private Building[] Houses => _city.Buildings().Where(b => b.IsHouse).ToArray();

    private void Occupies(Building house, int x, int y, int size)
    {
        Assert.Equal((x, y, size), (house.X, house.Y, (int)house.Size));
        for (int i = 0; i < size * size; i++)
        {
            Assert.Equal(house.Id, _city.BuildingAt(x + i % size, y + i / size));
            Assert.True((_city.Map.TerrainAt(x + i % size, y + i / size) & (Terrain.Building | Terrain.Garden)) == Terrain.Building);
        }
    }

    [Fact]
    public void ResidenceTakesClearLand()
    {
        var house = House(10, 10, 9, 15);
        Evolve();
        Occupies(house, 10, 10, 2);
        Assert.Equal((10, 20, 15, 65), (house.Level, house.Type, house.Population, house.Room));
        Assert.Contains(_city.Map.ImageAt(10, 10)!.Value.Index, new[] { 778, 779 });
    }

    [Fact]
    public void ResidenceTakesHousesBeforeClearLand()
    {
        var house = House(10, 10, 9, 15);
        foreach (var (x, y) in new[] { (9, 9), (10, 9), (9, 10) }) House(x, y, 3, 5, desirability: 0).AddFood(2, 7);
        Evolve();
        Occupies(house, 9, 9, 2);
        Assert.Equal((30, 21, 30), (house.Population, house.FoodStock(2), _city.Population));
        Assert.Equal(house.Id, Assert.Single(Houses).Id);
    }

    [Fact]
    public void NeighbourThatSticksOutIsSplit()
    {
        var house = House(10, 10, 9, 15);
        foreach (var (x, y) in new[] { (9, 9), (10, 9), (11, 9), (9, 10), (9, 11), (10, 13), (10, 12) }) Ground(x, y, Terrain.Rock);
        var merged = House(11, 10, 5, 23, desirability: 0);
        (merged.Size, merged.HouseSize, merged.IsMerged) = (2, 2, true);
        for (int i = 0; i < 4; i++)
        {
            _city.BuildingStore.SetAt(11 + i % 2, 10 + i / 2, merged.Id);
            Ground(11 + i % 2, 10 + i / 2, Terrain.Building);
        }
        Evolve();
        Occupies(house, 10, 10, 2);
        Assert.Equal(15 + 8 + 5, house.Population); // the first one keeps the rest
        Assert.Equal(new[] { (12, 10, 5, 5), (12, 11, 5, 5) }, Houses.Where(b => b.Id != house.Id).Select(b => (b.X, b.Y, b.Level, b.Population)).Order());
        Assert.Equal(38, _city.Population);
    }

    [Fact]
    public void GardensAreTheLastResort()
    {
        var house = House(10, 10, 13, 90);
        for (int y = 8; y < 14; y++)
            for (int x = 8; x < 14; x++)
                if (_city.BuildingAt(x, y) == 0) Ground(x, y, x < 10 ? Terrain.Rock : Terrain.Garden);
        Evolve();
        Occupies(house, 10, 10, 3);
        Assert.Equal(new GameImage("Pharaoh_General", 786), _city.Map.ImageAt(10, 10));
    }

    [Fact]
    public void HouseWithoutGroundSaysSo()
    {
        var house = House(10, 10, 9, 15);
        foreach (var (x, y) in new[] { (9, 9), (11, 11), (9, 11), (11, 9) }) Ground(x, y, Terrain.Road);
        Evolve();
        Assert.Equal((9, 1), (house.Level, (int)house.Size));
        Assert.Equal(104, Evolution.TextFor(house, Models(), 0));
        Ground(11, 11, Terrain.Groundwater);
        Evolve();
        Assert.Equal((10, false), (house.Level, house.HasNoSpace));
    }

    [Fact]
    public void ResidenceThatGoesDownIsFourPlots()
    {
        var house = House(10, 10, 10, 47, Awful);
        house.SetGoodStock(Building.Pottery, 9);
        Evolve(days: 3);
        var plots = Houses;
        Assert.Equal(new[] { 14, 11, 11, 11 }, plots.Select(b => b.Population).OrderDescending());
        Assert.All(plots, b => Assert.Equal((9, 1), (b.Level, (int)b.Size)));
        Assert.Equal((3, 9, 47), (house.GoodStock(Building.Pottery), plots.Sum(b => b.GoodStock(Building.Pottery)), _city.Population));
        Assert.Equal(4, plots.Select(b => _city.BuildingAt(b.X, b.Y)).Distinct().Count());
    }

    [Theory]
    [InlineData(14, 95, 6)]
    [InlineData(18, 95, 8)]
    public void LargerHousesLeaveGardensAround(int level, int people, int parts)
    {
        var house = House(10, 10, level, people, Awful);
        int size = house.Size, stay = people / parts + people % parts;
        Evolve(days: 3);
        Occupies(house, 10, 10, size - 1);
        Assert.Equal((level - 1, stay, stay), (house.Level, house.Population, _city.Population));
        for (int i = 0; i < size; i++)
        {
            Assert.Equal((0, 0), (_city.BuildingAt(10 + size - 1, 10 + i), _city.BuildingAt(10 + i, 10 + size - 1)));
            Assert.True((_city.Map.TerrainAt(10 + size - 1, 10 + i) & _city.Map.TerrainAt(10 + i, 10 + size - 1) & Terrain.Garden) != 0);
        }
    }

    [Fact]
    public void MagistrateAndTwoKindsOfLuxuriesAreNeeded()
    {
        const string magistrate = "0,0,0,0,0,0,1,0,0,0,0,0,0", luxuries = "0,0,0,0,0,0,0,0,0,0,0,2,0";
        var plot = House(5, 5, 4, 10);
        Evolve(models: Models(magistrate));
        Assert.Equal((4, 58), (plot.Level, Evolution.TextFor(plot, Models(magistrate), 0)));
        plot.Magistrate = 1;
        Evolve(models: Models(magistrate));
        Assert.Equal(5, plot.Level);

        var estate = House(10, 10, 18, 95);
        Assert.Equal(112, Evolution.TextFor(estate, Models(luxuries), 2));
        estate.SetGoodStock(Building.Luxuries, 2);
        Assert.Equal(110, Evolution.TextFor(estate, Models(luxuries), 1));
        Assert.Equal(101, Evolution.TextFor(estate, Models(luxuries), 2));
    }

    [Fact]
    public void LargerHousesUseMoreGoods()
    {
        var models = Models("0,0,0,0,0,0,0,0,0,2,0,0,0");
        var (plot, manor) = (House(5, 5, 4, 10), House(10, 10, 14, 95));
        foreach (var each in new[] { plot, manor })
        {
            var house = each;
            house.SetGoodStock(Building.Pottery, 10);
        }
        var food = new Food(new CityScene(_city, models, new Random(1)), null!, null!);
        food.UseGoods(isFirst: true);
        food.UseGoods(isFirst: false);
        Assert.Equal((9, 6), (plot.GoodStock(Building.Pottery), manor.GoodStock(Building.Pottery)));
    }
}
