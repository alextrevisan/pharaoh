using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The storage yards: a tower and eight spaces, each one a building of its own, with a single resource. Every one
    /// knows the next.
    /// </summary>
    internal class Storage(CityScene scene)
    {
        public const int Capacity = 400; // of one space
        private const int Side = 3;

        private readonly SavedCity _city = scene.City;

        /// <summary>Makes the spaces around a new tower.</summary>
        public void Build(Building tower)
        {
            var last = tower;
            for (int i = 1; i < Side * Side; i++)
            {
                if (_city.BuildingStore.New() is not { } space) return;
                var (x, y) = (tower.X + i % Side, tower.Y + i / Side);
                space.Create(BuildingCatalog.StorageSpace, x, y, 1, scene.Map);
                space.Previous = last.Id;
                last.Next      = space.Id;
                last           = space;
                _city.BuildingStore.SetAt(x, y, space.Id);
            }
        }

        public IEnumerable<Building> SpacesOf(Building tower)
        {
            int id = tower.Next;
            for (int i = 1; i < Side * Side && id != 0; i++)
            {
                var space = _city.Building(id);
                if (space is not { InUse: true, Type: BuildingCatalog.StorageSpace }) yield break;
                yield return space;
                id = space.Next;
            }
        }

        /// <summary>The building is a store: a storage yard or a granary, which only takes food.</summary>
        public static bool Has(Building building) => building.Type is BuildingCatalog.StorageYard or BuildingCatalog.Granary;

        public bool CanStore(Building store, int resource) =>
            store.Workers > 0 && _city.Accepts(store, resource) && RoomFor(store, resource) > 0;

        /// <summary>Cart men only take goods to stores where nobody is missing. Those with some workers still take gifts and what comes by sea.</summary>
        public bool CanReceive(Building store, int resource) => scene.HasAllStaff(store) && CanStore(store, resource);

        private Building? SpaceFor(Building tower, int resource)
        {
            Building? empty = null;
            foreach (var space in SpacesOf(tower))
            {
                if (space.Goods == 0) empty ??= space;
                else if (space.Stored == resource && space.Goods < Capacity) return space;
            }
            return empty;
        }

        public int StockOf(Building store, int resource) => store.Type == BuildingCatalog.Granary
            ? resource <= Building.FoodKinds ? store.GranaryStock(resource) : 0
            : SpacesOf(store).Where(s => s.Stored == resource).Sum(s => s.Goods);

        /// <summary>What all the yards have of it.</summary>
        public int StockOf(int resource) => _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace && b.Stored == resource).Sum(b => b.Goods);

        /// <summary>The player lets them use this store.</summary>
        public bool Lets(Building store, StoreUsers user) => !scene.StoresChooseUsers || _city.OrdersOf(store) is not { } orders || (orders.Barred & user) == 0;

        /// <summary>What the yards that let them in have of it.</summary>
        public int StockFor(StoreUsers user, int resource) => !scene.StoresChooseUsers ? StockOf(resource) : YardsFor(user).Sum(yard => StockOf(yard, resource));

        private IEnumerable<Building> YardsFor(StoreUsers user) => _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard && Lets(b, user));

        /// <summary>How much more of it fits, within what the special orders let in.</summary>
        public int RoomFor(Building store, int resource)
        {
            int free = store.Type == BuildingCatalog.Granary ? resource <= Building.FoodKinds ? store.GranarySpace : 0
                : SpacesOf(store).Where(space => space.Goods == 0 || space.Stored == resource).Sum(space => Capacity - space.Goods);
            return _city.OrdersOf(store) is { } orders ? Math.Clamp(orders.LimitOf(resource) - StockOf(store, resource), 0, free) : free;
        }

        /// <summary>Returns how much of it fit.</summary>
        public int Add(Building store, int resource, int amount)
        {
            int fits = Math.Min(amount, RoomFor(store, resource)), left = fits;
            if (store.Type == BuildingCatalog.Granary)
            {
                if (fits > 0) ChangeGranary(store, resource, fits);
                return fits;
            }
            while (left > 0 && SpaceFor(store, resource) is { } space)
            {
                int put = Math.Min(left, Capacity - space.Goods);
                space.Stored = resource;
                space.Goods += put;
                left        -= put;
                Show(space);
            }
            return fits - left;
        }

        private static void ChangeGranary(Building granary, int food, int amount)
        {
            granary.AddToGranary(food, amount);
            granary.GranarySpace -= amount;
        }

        /// <summary>Returns how much of it there was.</summary>
        public int Take(Building store, int resource, int amount)
        {
            int left = amount;
            if (store.Type == BuildingCatalog.Granary)
            {
                int taken = Math.Min(amount, StockOf(store, resource));
                if (taken > 0) ChangeGranary(store, resource, -taken);
                return taken;
            }
            foreach (var each in SpacesOf(store).Where(s => s.Stored == resource && s.Goods > 0).ToArray())
            {
                var space = each;
                int taken = Math.Min(left, space.Goods);
                space.Goods -= taken;
                left        -= taken;
                if (space.Goods == 0) space.Stored = 0;
                Show(space);
                if (left == 0) break;
            }
            return amount - left;
        }

        /// <summary>Takes it from one yard after another, of those that let them in. Returns how much there was.</summary>
        public int TakeFromYards(StoreUsers user, int resource, int amount)
        {
            int left = amount;
            foreach (var yard in YardsFor(user).ToArray()) left -= Take(yard, resource, left);
            return amount - left;
        }

        /// <summary>The spaces have the road of their tower.</summary>
        public void ShareRoad(Building tower)
        {
            foreach (var each in SpacesOf(tower))
            {
                var space = each;
                (space.EntryDistance, space.Road) = (tower.EntryDistance, tower.Road);
            }
        }

        private void Show(Building space) => scene.Show(space, StorageImages.For(space.Stored, space.Goods));
    }
}
