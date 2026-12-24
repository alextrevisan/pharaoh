using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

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
                if (_city.NewBuilding() is not { } space) return;
                var (x, y) = (tower.X + i % Side, tower.Y + i / Side);
                space.Create(BuildingCatalog.StorageSpace, x, y, 1, scene.Map);
                space.Previous = last.Id;
                last.Next      = space.Id;
                last           = space;
                _city.SetBuildingAt(x, y, space.Id);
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

        public bool CanStore(Building tower, int resource) =>
            tower.Workers > 0 && _city.Accepts(tower, resource) && SpaceFor(tower, resource) != null;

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

        public int StockOf(Building tower, int resource) => SpacesOf(tower).Where(s => s.Stored == resource).Sum(s => s.Goods);

        /// <summary>What all the yards have of it.</summary>
        public int StockOf(int resource) => _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageSpace && b.Stored == resource).Sum(b => b.Goods);

        /// <summary>How much more of it fits.</summary>
        public int RoomFor(Building tower, int resource) =>
            SpacesOf(tower).Where(space => space.Goods == 0 || space.Stored == resource).Sum(space => Capacity - space.Goods);

        public bool HasSpace(Building tower, int resource) => SpaceFor(tower, resource) != null;

        /// <summary>Returns how much of it fit.</summary>
        public int Add(Building tower, int resource, int amount)
        {
            int left = amount;
            while (left > 0 && SpaceFor(tower, resource) is { } space)
            {
                int fits = Math.Min(left, Capacity - space.Goods);
                space.Stored = resource;
                space.Goods += fits;
                left        -= fits;
                Show(space);
            }
            return amount - left;
        }

        /// <summary>Returns how much of it there was.</summary>
        public int Take(Building tower, int resource, int amount)
        {
            int left = amount;
            foreach (var each in SpacesOf(tower).Where(s => s.Stored == resource && s.Goods > 0).ToArray())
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
