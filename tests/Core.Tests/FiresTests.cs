using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class FiresTests
{
    private const int Size = 40, Border = (CityMap.GridSize - Size) / 2, Desert = 2;

    private static CityScene Scene(int climate, int seed = 1)
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        file[75][984] = (byte)climate;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int cell = (y + Border) * CityMap.GridSize + x + Border;
                BitConverter.TryWriteBytes(file[7].AsSpan(cell * 4), 14253 + 321);
                file[8][cell] = CityMap.SingleCell;
            }
        return new CityScene(SavedCity.From(file)!, BuildingModels.Parse("114,Potter,{,90,-4,1,1,4,12,10,0,0,0,}\n"), new Random(seed));
    }

    private static Building Put(CityScene scene, int type, int x, int y, int size = 1)
    {
        var building = scene.City.NewBuilding()!.Value;
        building.Create(type, x, y, size, scene.Map);
        foreach (var (column, row) in CityScene.SquareFrom(building)) scene.City.SetBuildingAt(column, row, building.Id);
        return building;
    }

    private static bool Burns(CityScene scene, int x, int y) => scene.City.Building(scene.City.BuildingAt(x, y)).Type == BuildingCatalog.BurningRuin;

    [Theory]
    [InlineData(0, 8)]
    [InlineData(Desert, 4)]
    public void FireSpreadsMoreOftenInTheDesert(int climate, int days)
    {
        for (int seed = 0; seed < 60; seed++)
        {
            var scene = Scene(climate, seed);
            var fires = new Fires(scene, null!);
            Put(scene, BuildingCatalog.BurningRuin, 10, 10);
            Put(scene, BuildingCatalog.Potter, 10, 9);
            for (int day = 1; day < days; day++) fires.Burn();
            Assert.False(Burns(scene, 10, 9));
        }
        Assert.Contains(Enumerable.Range(0, 60), seed =>
        {
            var scene = Scene(climate, seed);
            var fires = new Fires(scene, null!);
            Put(scene, BuildingCatalog.BurningRuin, 10, 10);
            Put(scene, BuildingCatalog.Potter, 10, 9);
            for (int day = 1; day <= days; day++) fires.Burn();
            return Burns(scene, 10, 9);
        });
    }

    [Fact]
    public void AllTheFiresOfAYearSpreadToTheSameSide()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var scene = Scene(Desert, seed);
            var fires = new Fires(scene, null!);
            fires.TurnYear();
            for (int i = 0; i < 30; i++)
            {
                var (x, y) = (2 + i % 6 * 6, 2 + i / 6 * 6);
                Put(scene, BuildingCatalog.BurningRuin, x, y);
                foreach (var way in Paths.Directions) Put(scene, BuildingCatalog.Potter, x + way.X, y + way.Y);
            }
            for (int day = 0; day < 4; day++) fires.Burn();
            var sides = Enumerable.Range(0, 30).SelectMany(i => Paths.Directions.Where(way => Burns(scene, 2 + i % 6 * 6 + way.X, 2 + i / 6 * 6 + way.Y))).Distinct();
            Assert.Single(sides);
        }
    }

    [Theory]
    [InlineData(60, true)] // a temple, which never catches fire by itself
    [InlineData(BuildingCatalog.Well, false)]
    [InlineData(BuildingCatalog.StorageSpace, true)]
    public void FireReachesNeighborsWithoutRiskUnlessTheyAreFireproof(int type, bool burns)
    {
        bool hasBurnt = false;
        for (int seed = 0; seed < 60 && !hasBurnt; seed++)
        {
            var scene = Scene(Desert, seed);
            Put(scene, BuildingCatalog.BurningRuin, 10, 10);
            Put(scene, type, 10, 9);
            var fires = new Fires(scene, null!);
            for (int day = 0; day < 30; day++) fires.Burn();
            hasBurnt = scene.City.Building(scene.City.BuildingAt(10, 9)).Type != type;
        }
        Assert.Equal(burns, hasBurnt);
    }

    [Theory]
    [InlineData(0, 10, 50)]
    [InlineData(Desert, 13, 53)]
    public void WorkplacesHaveMoreRiskInTheDesert(int climate, int least, int most)
    {
        var scene    = Scene(climate);
        var workshop = Put(scene, BuildingCatalog.Potter, 10, 10);
        var fires    = new Fires(scene, null!);
        var steps    = Enumerable.Range(0, 400).Select(_ =>
        {
            workshop.FireRisk = 0;
            fires.Update();
            return workshop.FireRisk;
        }).Where(risk => risk > 0).ToArray();
        Assert.Equal((least, most), (steps.Min(), steps.Max()));
    }
}
