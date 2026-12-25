using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

/// <summary>A river on the west and grass on the rest, or a floodplain between them.</summary>
public class IrrigationTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, River = 3, RoadRow = 20;
    private static readonly BuildingModels Models = BuildingModels.Parse(
        "8,Irrigation Ditch,{,8,0,0,0,0,0,0,0,0,0,}\n90,Water Lift,{,30,-3,1,1,3,5,0,0,0,0,}\n100,Barley Farm,{,40,-2,1,1,2,10,0,0,0,0,}\n");

    private SavedCity _city = null!;
    private CityLife _life = null!;
    private Construction _construction = null!;

    private void Start(int plain = 0)
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[75].AsSpan(908), (short)(Size - 1));
        BitConverter.TryWriteBytes(file[75].AsSpan(910), (short)RoadRow);
        BitConverter.TryWriteBytes(file[37], -100);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                bool isRoad = y == RoadRow && x >= River + plain;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + (isRoad ? 1022 : x < River ? 1157 : x < River + plain ? 909 : 321));
                file[8][cell]   = CityMap.SingleCell;
                file[135][cell] = 50;
                BitConverter.TryWriteBytes(file[10].AsSpan(cell * 4), (int)((isRoad ? Terrain.Road : 0)
                    | (x < River ? Terrain.Water : x < River + plain ? Terrain.Floodplain : Terrain.Groundwater | Terrain.Meadow)));
            }
        file.Mission  = 2;
        file[75][1032 + 7 * 2] = 1; // otherwise it would be the first mission
        _city         = SavedCity.From(file)!;
        _city.Funds   = 9000;
        _life         = new CityLife(_city, Models, seed: 1);
        _construction = new Construction(_city.Map, Models, _city);
        _construction.Settled += _life.OnBuilt;
        _life.Changed         += _construction.Forget;
    }

    private BuildResult Build(int type, (int X, int Y) from, (int X, int Y)? to = null)
    {
        _construction.Preview(BuildTool.For(BuildingCatalog.Find(type)!), from, to ?? from);
        return _construction.Commit();
    }

    private Building Only(int type) => _city.Buildings().Single(b => b.Type == type);
    private bool Is(int x, int y, Terrain what) => (_city.Map.TerrainAt(x, y) & what) != 0;
    private int Image(int x, int y) => _city.Map.ImageAt(x, y)!.Value.Index;

    private void Flow()
    {
        var scene   = new CityScene(_city, Models, new Random(1));
        var walking = new Walking(scene);
        var storage = new Storage(scene);
        var flood   = new Flood(scene);
        new Irrigation(scene, flood, new Farming(scene, walking, flood, new Industry(scene, walking, storage), new Monuments(scene, walking, storage, new Obelisks(scene, walking, storage), new SunTemples(scene, walking, storage, new Sleds(scene, walking, storage)), new Sphinxes(scene, walking)))).Flow();
    }

    private void Staff(int workers)
    {
        var lift = Only(BuildingCatalog.WaterLift);
        lift.Workers = workers;
    }

    [Fact]
    public void ALiftStandsHalfInTheRiver()
    {
        Start();

        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.WaterLift, (10, 10)));
        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.WaterLift, (River, 10)));
        Build(BuildingCatalog.WaterLift, (River - 1, 10));

        Assert.Equal(3, Only(BuildingCatalog.WaterLift).Side);
        Assert.Equal(853, Image(River, 10));
        Assert.True(Is(River - 1, 10, Terrain.Water));
    }

    [Fact]
    public void ALiftMayStandBesideTheFloodplain()
    {
        Start(plain: 4);

        Assert.Equal(BuildResult.WrongSite, Build(BuildingCatalog.WaterLift, (River + 3, 10)));
        Build(BuildingCatalog.WaterLift, (River + 4, 10));

        Assert.Equal((3, 857), (Only(BuildingCatalog.WaterLift).Side, Image(River + 4, 10)));
    }

    [Fact]
    public void TheWaterGoesFromTheLiftAlongTheDitchToTheFarms()
    {
        Start();
        Build(BuildingCatalog.WaterLift, (River - 1, 10));
        Build(BuildingCatalog.Ditch, (River + 1, 10), (12, 10));
        Build(BuildingCatalog.BarleyFarm, (10, 12));
        Build(BuildingCatalog.BarleyFarm, (20, 12));

        Flow();
        Assert.Equal((LiftState.Ready, 1253 + 48), (Only(BuildingCatalog.WaterLift).Lift, Image(8, 10)));
        Staff(5);
        Flow();

        Assert.Equal((LiftState.Working, 1253), (Only(BuildingCatalog.WaterLift).Lift, Image(8, 10)));
        Assert.Equal([true, false], _city.Buildings().Where(b => b.Type == BuildingCatalog.BarleyFarm).OrderBy(b => b.X).Select(b => b.IsIrrigated));
        Assert.True(Is(14, 12, Terrain.Watered));
        Assert.False(Is(15, 10, Terrain.Watered));
        Assert.Equal((2198, 2199), (Image(10, 12), Image(20, 12)));

        Staff(0);
        Flow();
        Assert.Equal(1253 + 48, Image(8, 10));
        Assert.False(Is(14, 12, Terrain.Watered));
    }

    [Fact]
    public void WateredLandIsStillFreeToBuildOn()
    {
        Start();
        Build(BuildingCatalog.WaterLift, (River - 1, 10));
        Build(BuildingCatalog.Ditch, (River + 1, 10), (12, 10));
        Staff(5);
        Flow();

        Assert.Equal(BuildResult.Done, Build(BuildingCatalog.Garden, (8, 11)));
        Assert.True(Is(8, 11, Terrain.Garden));
    }

    [Fact]
    public void DitchesCostByTheCellAndCanBeUndoneAndCleared()
    {
        Start();
        Build(BuildingCatalog.Ditch, (6, 10), (10, 10));

        Assert.Equal(9000 - 5 * 8, _city.Funds);
        _construction.Undo();
        Assert.False(Is(8, 10, Terrain.Ditch));

        Build(BuildingCatalog.Ditch, (6, 10), (10, 10));
        _construction.Preview(BuildTool.Clear, (8, 10), (8, 10));
        _construction.Commit();
        Assert.False(Is(8, 10, Terrain.Ditch));
        Assert.True(Is(7, 10, Terrain.Ditch));
    }

    [Fact]
    public void RoadsAndDitchesCrossButDoNotShareTheirWay()
    {
        Start();
        Build(BuildingCatalog.Ditch, (12, 17), (12, 23));

        Assert.True(Is(12, RoadRow, Terrain.Road) && Is(12, RoadRow, Terrain.Ditch));
        Assert.Equal(1253 + 48 + 16, Image(12, RoadRow));
        Assert.Equal(1253 + 48 + 1, Image(12, RoadRow - 1));

        Build(BuildingCatalog.Ditch, (15, RoadRow), (18, RoadRow));
        Assert.False(Is(16, RoadRow, Terrain.Ditch));

        _construction.Preview(BuildTool.Road, (10, 22), (14, 22));
        _construction.Commit();
        Assert.True(Is(12, 22, Terrain.Road) && Is(12, 22, Terrain.Ditch));
        _construction.Preview(BuildTool.Clear, (12, 22), (12, 22));
        _construction.Commit();
        Assert.False(Is(12, 22, Terrain.Road) || Is(12, 22, Terrain.Ditch));
    }

    [Fact]
    public void TheRiverFillsTheDitchesOfTheFloodplain()
    {
        Start(plain: 4);
        Build(BuildingCatalog.Ditch, (River, 10), (River + 6, 10));
        Build(BuildingCatalog.Ditch, (River + 2, 14), (River + 6, 14));

        Flow();

        Assert.Equal(1253, Image(River + 5, 10));
        Assert.Equal(1253 + 21, Image(River + 2, 10));
        Assert.Equal(1253 + 48, Image(River + 5, 14)); // it does not get to the river
    }

    [Fact]
    public void DitchesDoNotTakeThePlaceOfPlazas()
    {
        Start();
        var plaza = _city.Map.CellAt(15, RoadRow) with { Image = _city.Map.NumberOf(new GameImage("Pharaoh_General", Beautification.FirstPlaza)) };
        _city.Map.SetCell(15, RoadRow, plaza);
        Build(BuildingCatalog.Ditch, (15, 17), (15, 23));

        Assert.True(Is(15, RoadRow, Terrain.Road));
        Assert.False(Is(15, RoadRow, Terrain.Ditch));
    }
}
