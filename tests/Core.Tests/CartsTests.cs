using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class CartsTests
{
    // Measured in saved games of the original, except for the last ones, which are in the order of the images.
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(1, 208, 2)]
    [InlineData(1, 456, 3)]
    [InlineData(10, 100, 28)]
    [InlineData(12, 0, 75)]
    [InlineData(12, 100, 34)]
    [InlineData(13, 100, 35)]
    [InlineData(14, 200, 38)]
    [InlineData(14, 400, 39)]
    [InlineData(14, 800, 40)]
    [InlineData(18, 100, 50)]
    [InlineData(21, 100, 59)]
    [InlineData(23, 10, 65)]
    [InlineData(24, 100, 68)]
    [InlineData(28, 100, 72)]
    [InlineData(29, 100, 76)]
    [InlineData(30, 100, 79)]
    public void EachLoadHasItsCart(int resource, int amount, int cart) => Assert.Equal(cart, Carts.CartFor(resource, amount));
}
