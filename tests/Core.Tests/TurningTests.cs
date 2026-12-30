using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

public class TurningTests
{
    private static readonly int[] Turns = [0, 1, 2, 3];

    [Fact]
    public void EachCellGoesToAnotherPlaceAndBack()
    {
        const int size = 40;
        Assert.Equal([(0, 0), (0, 39), (39, 39), (39, 0)], Turns.Select(turn => Turning.ToView(0, 0, size, turn))); // north, left, below, right
        foreach (int turn in Turns)
        {
            var (x, y) = Turning.ToView(7, 12, size, turn);
            Assert.Equal((7, 12), Turning.FromView(x, y, size, turn));
        }
        Assert.Equal([3, 0, 1], new[] { -1, 4, 5 }.Select(Turning.Normal));
    }

    [Fact]
    public void APieceIsHeldByTheCellThatIsAtItsLeft()
    {
        const int size = 40, side = 3;
        var cells = Enumerable.Range(0, side * side).Select(i => (X: 10 + i % side, Y: 10 + i / side)).ToArray();
        foreach (int turn in Turns)
        {
            var left = cells.MinBy(cell => Turning.ToView(cell.X, cell.Y, size, turn) is var (x, y) ? x - y : 0);
            Assert.Equal(left, Turning.LeftOf(10, 12, side, turn));
        }
    }

    [Fact]
    public void ImagesGoRoundOneQuarterAtATime()
    {
        foreach (var image in Construction.Images.Where(image => !Walls.Is(image) && image.Archive != "AbuSimbel")) // from behind that one there is only the cliff
        {
            var next = Turning.Of(image, 1);
            Assert.Equal(Turning.Of(image, 2), Turning.Of(next, 1));
            Assert.Equal(image, Turning.Of(Turning.Of(image, 3), 1));
        }
        Assert.Equal([956, 957], new[] { 0, 1 }.Select(turn => Turning.Of(new GameImage("Pharaoh_Terrain", 956), turn).Index)); // a straight road goes the other way
    }

    [Fact]
    public void WhoeverWalksIsSeenFromTheOtherSides()
    {
        var (city, life, construction) = CityLifeTests.Village();
        construction.Preview(BuildTool.For(BuildingCatalog.Find(BuildingCatalog.Physician)!), (10, 8), (10, 8));
        Assert.Equal(BuildResult.Done, construction.Commit());
        for (int i = 0; i < 5000 && !life.View.VisibleFigures().Any(); i++) life.Advance();
        var usual = life.View.VisibleFigures().ToArray();
        Assert.NotEmpty(usual);
        foreach (int turn in Turns)
        {
            life.View.Turn = turn;
            var seen = life.View.VisibleFigures().ToArray();
            Assert.Equal(usual.Select(f => (f.Id, f.X, f.Y)), seen.Select(f => (f.Id, f.X, f.Y))); // the city is the same
            foreach (var (before, now) in usual.Zip(seen))
            {
                int side = city.Figure(before.Id).Facing;
                Assert.Equal(before.Image - side + Turning.Direction(side, turn), now.Image);
            }
        }
        life.View.Turn = 4;
        Assert.Equal(usual, life.View.VisibleFigures());
    }

    [Fact]
    public void ABuildingKeepsItsGroundWhenTheViewTurns()
    {
        var (city, life, _) = CityLifeTests.Village();
        life.View.Choose(Overlay.Fire);
        var house = city.Buildings().First(b => b.InUse && b.IsHouse);
        foreach (int turn in Turns)
        {
            life.View.Turn = turn;
            var left = Turning.LeftOf(house.X, house.Y + house.Size - 1, house.Size, turn);
            Assert.Contains(life.View.VisiblePiles(), each => each.At == left);
            Assert.NotNull(life.View.ImageAt(house.X, house.Y));
        }
        Assert.Same(Reversals.None, Reversals.Of(city, 0));
        Assert.Equal((5, 6), Reversals.Of(city, 2).PlaceOf(5, 6)); // without monuments nothing changes places
    }

    [Fact]
    public void AMissileTurnsWithTheView()
    {
        var (city, _, _) = CityLifeTests.Village();
        var arrow = city.NewFigure()!.Value;
        arrow.Type  = Fighters.Arrow;
        arrow.Image = Fighters.MissileOf(Fighters.Arrow) + 3;
        Assert.Equal([3, 27, 19, 11], Turns.Select(turn => Sides.ImageOf(arrow, turn) - Fighters.MissileOf(Fighters.Arrow)));
    }
}
