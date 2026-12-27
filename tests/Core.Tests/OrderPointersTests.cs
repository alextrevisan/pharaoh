using Pharaoh.Core.Simulation;
using Xunit;

public class OrderPointersTests
{
    [Theory]
    [InlineData(ShipOrder.Seek, false, OrderPointer.Seek)]
    [InlineData(ShipOrder.Hold, false, OrderPointer.HoldWarship)]
    [InlineData(ShipOrder.Engage, false, OrderPointer.Ship)]
    [InlineData(ShipOrder.Engage, true, OrderPointer.Bow)]
    [InlineData(null, false, OrderPointer.Usual)]
    public void WarshipsShowTheirOrderOrTheirWeapon(ShipOrder? order, bool isOverEnemy, OrderPointer pointer)
        => Assert.Equal(pointer, OrderPointers.OfWarship(order, isOverEnemy));

    [Theory]
    [InlineData(ShipOrder.Embark, false, true, true, OrderPointer.Embark)]
    [InlineData(ShipOrder.Embark, false, false, true, OrderPointer.Sail)]
    [InlineData(ShipOrder.Disembark, true, false, true, OrderPointer.Disembark)]
    [InlineData(ShipOrder.Disembark, true, false, false, OrderPointer.Sail)]
    [InlineData(ShipOrder.Return, false, true, true, OrderPointer.Embark)]
    [InlineData(ShipOrder.Hold, false, true, true, OrderPointer.HoldTransport)]
    [InlineData(ShipOrder.Evade, false, false, false, OrderPointer.Evade)]
    public void TransportsShowWhatTheyWouldDoThere(ShipOrder order, bool isLoaded, bool isOverCompany, bool isOverLand, OrderPointer pointer)
        => Assert.Equal(pointer, OrderPointers.OfTransport(order, isLoaded, isOverCompany, isOverLand));
}
