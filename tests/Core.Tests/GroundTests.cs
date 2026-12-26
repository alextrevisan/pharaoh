using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

public class GroundTests
{
    private const int Size = 40, Cells = 228 * 228;

    private readonly CityMap _map;
    private readonly byte[] _random = new byte[Cells];

    public GroundTests()
    {
        var images = new byte[Cells * 4];
        System.Array.Fill(images, (byte)1);
        _map = CityMap.Create(Size, 1, images, new byte[Cells], new byte[Cells * 4], _random)!;
        (_map.Groundwater, _map.Fertility) = (new byte[Cells], new byte[Cells]);
        System.Array.Fill(_random, (byte)0x15);
    }

    private void Land(Terrain terrain, byte water = 0, byte fertility = 0)
    {
        System.Array.Fill(_map.Groundwater!, water);
        System.Array.Fill(_map.Fertility!, fertility);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++) SetTerrain((x, y), terrain);
    }

    private void SetTerrain((int X, int Y) at, Terrain terrain) => _map.SetCell(at.X, at.Y, _map.CellAt(at.X, at.Y) with { Terrain = terrain });

    [Theory]
    [InlineData(1, 1, 1507 + 5)]
    [InlineData(100, 1, 1455 + 36)]
    [InlineData(80, 1, 1491 + 5)]
    [InlineData(80, 95, 1499 + 5)]
    [InlineData(40, 50, 1455 + 12 + 6)]
    public void MeadowsKeepTheirFlowers(byte fertility, byte water, int image)
    {
        Land(Terrain.Meadow | Terrain.Groundwater, water, fertility);

        Assert.Equal(new GameImage("Pharaoh_Terrain", image), Ground.For(_map, (20, 20)));
    }

    [Fact]
    public void GrassIsDrawnByWhatIsAroundIt()
    {
        Land(Terrain.Groundwater, water: 95);
        SetTerrain((20, 20), Terrain.Building | Terrain.Groundwater);

        var ground = Ground.Lay(_map, [(20, 20)], isCleared: false);

        Assert.DoesNotContain((20, 20), ground.Keys);
        Assert.Equal(11 * 11 - 1, ground.Count);
        // The number 0x15 is the 10th variation of 12.
        Assert.Equal([253 + 9, 277 + 9, 265 + 9], new[] { 21, 22, 23 }.Select(x => ground[(x, 20)].Index));
    }

    [Fact]
    public void GrassGetsThinnerAwayFromTheWater()
    {
        Land(Terrain.Groundwater, water: 40);
        Assert.Equal(new GameImage("Pharaoh_Terrain", 217 + 5), Ground.For(_map, (20, 20)));
    }

    [Fact]
    public void ClearedDesertGetsTheLargestPiecesOfSandThatFit()
    {
        Land(0);
        var cleared = new List<(int X, int Y)>();
        for (int y = 10; y < 14; y++)
            for (int x = 10; x < 15; x++) cleared.Add((x, y));

        var ground = Ground.Lay(_map, cleared, isCleared: true);

        Assert.Equal(cleared.ToHashSet(), ground.Keys.ToHashSet());
        Assert.Equal(Enumerable.Range(491 + 42, 16), cleared.Where(at => at.X < 14).Select(at => ground[at].Index));
        Assert.Equal(491 + 5, ground[(14, 10)].Index);
        Assert.Empty(Ground.Lay(_map, cleared, isCleared: false));
    }

    /// <summary>All the desert gets its sand when a city opens, and nothing else changes.</summary>
    [Fact]
    public void OpeningACityLaysItsSand()
    {
        Land(0);
        SetTerrain((20, 20), Terrain.Road);
        var road = _map.CellAt(20, 20);
        _map.LaySand();
        Assert.Equal(road, _map.CellAt(20, 20));
        Assert.Equal(491 + 42, _map.ImageAt(3, 3)!.Value.Index); // the first with room for a large piece
        var sand = _map.CellAt(21, 20);
        _map.LaySand();
        Assert.Equal(sand, _map.CellAt(21, 20));
    }
}
