namespace Pharaoh.Core.Simulation
{
    /// <summary>The mouse pointers for when a company or a ship waits to be told where to go, by their number in the program of the game.</summary>
    public enum OrderPointer
    {
        Usual = 102, Sword = 136, Bow = 148, Chariot = 149, March = 150, Column = 152, Row = 153, LooseRow = 154, LooseColumn = 155, MopUp = 156,
        Ship = 142, Disembark = 144, Embark = 145, HoldTransport = 146, HoldWarship = 147, Evade = 157, Seek = 159, Sail = 160,
    }

    internal static class OrderPointers
    {
        /// <summary>Over an enemy it is the weapon of the company, and otherwise how it will stand there.</summary>
        public static OrderPointer Of(CompanyOrders company, bool isOverEnemy)
        {
            if (company.Kind == SoldierKind.Charioteers && company.Formation == Formation.Nearby) return OrderPointer.Chariot;
            if (isOverEnemy) return company.Kind == SoldierKind.Infantry ? OrderPointer.Sword : OrderPointer.Bow;
            return company.Formation switch
            {
                Formation.Column      => OrderPointer.Column,
                Formation.Row         => OrderPointer.Row,
                Formation.LooseRow    => OrderPointer.LooseRow,
                Formation.LooseColumn => OrderPointer.LooseColumn,
                Formation.MopUp       => OrderPointer.MopUp,
                _                     => OrderPointer.March,
            };
        }

        public static OrderPointer OfWarship(ShipOrder? order, bool isOverEnemy) => isOverEnemy ? OrderPointer.Bow : order switch
        {
            ShipOrder.Seek   => OrderPointer.Seek,
            ShipOrder.Hold   => OrderPointer.HoldWarship,
            ShipOrder.Engage => OrderPointer.Ship,
            _                => OrderPointer.Usual,
        };

        /// <summary>It may take a company of the city that is under the mouse, or leave on land the one that it has.</summary>
        public static OrderPointer OfTransport(ShipOrder? order, bool isLoaded, bool isOverCompany, bool isOverLand)
        {
            bool embarks = !isLoaded && isOverCompany, disembarks = isLoaded && isOverLand;
            return order switch
            {
                ShipOrder.Hold      => OrderPointer.HoldTransport,
                ShipOrder.Evade     => OrderPointer.Evade,
                ShipOrder.Embark    => embarks ? OrderPointer.Embark : OrderPointer.Sail,
                ShipOrder.Disembark => disembarks ? OrderPointer.Disembark : OrderPointer.Sail,
                ShipOrder.Return    => embarks ? OrderPointer.Embark : disembarks ? OrderPointer.Disembark : OrderPointer.Sail,
                _                   => OrderPointer.Sail,
            };
        }
    }
}
