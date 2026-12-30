using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The special orders the player may give to a storage yard, a granary or a bazaar.</summary>
    public sealed class Instructions
    {
        private static readonly StoreUsers[] OfYard = Enum.GetValues<StoreUsers>().Where(user => user != StoreUsers.None).ToArray(), OfGranary = [StoreUsers.Bazaars, StoreUsers.Stores];

        private Instructions(int type, StorageOrders orders, IReadOnlyList<int> resources) => (Type, Orders, Resources) = (type, orders, resources);

        /// <summary>The type of the building.</summary>
        public int Type { get; }
        public StorageOrders Orders { get; }
        /// <summary>What the building may have, of all that is known in the city.</summary>
        public IReadOnlyList<int> Resources { get; }

        /// <summary>Those whom the player may keep out.</summary>
        public IReadOnlyList<StoreUsers> Users => Type switch { BuildingCatalog.StorageYard => OfYard, BuildingCatalog.Granary => OfGranary, _ => [] };

        public bool IsBazaar => Type == BuildingCatalog.Bazaar;

        /// <summary>Null if the building takes no orders.</summary>
        internal static Instructions? For(SavedCity city, Building building, IEnumerable<int> known) => city.OrdersOf(building) is not { } orders ? null
            : new Instructions(building.Type, orders, known.Where(resource => building.Type switch
            {
                BuildingCatalog.Granary => resource <= Building.FoodKinds,
                BuildingCatalog.Bazaar  => resource <= Building.FoodKinds || Reports.Goods.Contains(resource),
                _                       => true,
            }).ToArray());
    }
}
