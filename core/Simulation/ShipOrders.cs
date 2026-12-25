using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the player sees of a ship of the city, and what it may be told to do.</summary>
    public sealed class ShipOrders
    {
        // The hull in percent, from the strongest.
        private static readonly int[] Hulls = [90, 70, 50, 30, 15];

        private readonly SavedCity _city;
        private readonly Navy _navy;
        private readonly Army _army;
        private readonly int _number, _type;

        internal ShipOrders(SavedCity city, Navy navy, Army army, Figure ship) => (_city, _navy, _army, _number, _type) = (city, navy, army, ship.Id, ship.Type);

        private Figure Ship => _city.Figure(_number);

        /// <summary>It did not sink meanwhile.</summary>
        public bool Exists    => Ship.InUse && Ship.Type == _type;
        public bool IsWarship => _type == Navy.Warship;
        /// <summary>From 0, very strong, to 5, weak.</summary>
        public int Hull
        {
            get
            {
                int percent = Ship.Life * 100 / System.Math.Max(1, Ship.MostLife), tier = 0;
                while (tier < Hulls.Length && percent <= Hulls[tier]) tier++;
                return tier;
            }
        }
        /// <summary>From 0, rested, to 2, exhausted.</summary>
        public int Fatigue    => Ship.CrewState;
        /// <summary>The company it carries, or null.</summary>
        public CompanyOrders? Aboard => Exists && Ship.HasTroops ? new CompanyOrders(_city, _army, Ship.CompanyAboard) : null;
        /// <summary>It may be told to go somewhere.</summary>
        public bool Obeys     => Exists && Navy.Obeys(Ship) && Ship.Action != Navy.InRepair;

        /// <summary>It serves the kingdom far away.</summary>
        public bool IsAway     => Exists && Navy.IsServing(Ship);
        /// <summary>It is one of those that go when the kingdom needs ships.</summary>
        public bool IsChosen
        {
            get => Exists && Ship.IsChosen;
            set
            {
                if (Exists) _navy.Choose(Ship, value);
            }
        }
        /// <summary>It is at its wharf, or on the way there.</summary>
        public bool IsBoundHome => Exists && _navy.IsBoundHome(Ship);
        public (int X, int Y) Place => Ship.At;

        /// <summary>What it is doing, or null if that is none of the orders.</summary>
        public ShipOrder? Current => IsWarship ? Ship.Action switch
        {
            Navy.Holding  => ShipOrder.Hold,
            Navy.Engaging => ShipOrder.Engage,
            Navy.Seeking  => ShipOrder.Seek,
            Navy.ToRepair or Navy.InRepair => ShipOrder.Repair,
            Navy.ToWharf  => ShipOrder.Return,
            _             => null,
        } : Ship.Action switch
        {
            Navy.Holding   => ShipOrder.Hold,
            Navy.Evading   => ShipOrder.Evade,
            Navy.ToCompany => ShipOrder.Embark,
            Navy.ToLanding => ShipOrder.Disembark,
            Navy.TransportToRepair or Navy.InRepair => ShipOrder.Repair,
            _              => ShipOrder.Return,
        };

        public bool CanTake(ShipOrder order) => Exists && _navy.CanTake(Ship, order);

        public void Give(ShipOrder order)
        {
            if (Exists) _navy.Give(Ship, order);
        }

        /// <summary>Goes there, or after the enemy in the cell. False if it cannot.</summary>
        public bool Send(int x, int y) => Exists && _navy.Send(Ship, x, y);
    }
}
