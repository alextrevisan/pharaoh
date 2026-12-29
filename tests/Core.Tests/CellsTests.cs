using System;
using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

public class CellsTests
{
    [Fact]
    public void SidesStartAtTheNorthAndTurnClockwise() => Assert.Equal([(0, -1), (1, 0), (0, 1), (-1, 0)], Cells.Sides);

    [Fact]
    public void ASquareGoesRowByRow() => Assert.Equal([(3, 5), (4, 5), (3, 6), (4, 6)], Cells.Square(3, 5, 2));

    [Fact]
    public void TheFirstOfNothingIsNull() => Assert.Null(Array.Empty<int>().FirstOrNull());

    [Fact]
    public void AFirstThatIsTheDefaultIsNotNull() => Assert.Equal(0, new[] { 0, 1 }.FirstOrNull());
}
