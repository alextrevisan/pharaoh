using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>The records of the buildings, and which building is in each cell. Number 0 belongs to none.</summary>
    internal sealed class BuildingStore
    {
        internal const int Records = 32;
        private const int Grid = 9, Highest = 93, Sequence = 117;
        private const int Places = 4000;

        private readonly CityMap _map;
        private readonly byte[] _records, _grid, _savedHighest, _sequence;

        // No number above this one is in use, so that a loop does not go through all the free places. It does not go down when the last
        // one is deleted, and is not saved. Only New puts a free place in use. It belongs to this city and not to its file: two cities
        // from one SaveFile would not see the new records of each other.
        private int _highest = Places - 1;

        public BuildingStore(SaveFile file, CityMap map)
        {
            _map = map;
            (_records, _grid, _savedHighest, _sequence) = (file[Records], file[Grid], file[Highest], file[Sequence]);
            while (_highest > 0 && !this[_highest].InUse) _highest--;
        }

        public Building this[int id] => new(_records, id);

        /// <summary>Those in use.</summary>
        public IEnumerable<Building> All()
        {
            for (int id = 1; id <= _highest; id++) // it may grow meanwhile
                if (this[id] is { InUse: true } building) yield return building;
        }

        /// <summary>A free record already initialized, or null if there is no room for another.</summary>
        public Building? New() => New(1)?[0];

        /// <summary>
        /// Free records with numbers in a row, or null if there is no room for them. The original finds the first part of
        /// a monument from the number of any other.
        /// </summary>
        public Building[]? New(int count)
        {
            int free = 0;
            for (int id = 1; id < Places; id++)
            {
                free = this[id].InUse ? 0 : free + 1;
                if (free == count) return Enumerable.Range(id - count + 1, count).Select(Start).ToArray();
            }
            return null;

            Building Start(int id)
            {
                var building = this[id];
                building.Create();
                _highest = Math.Max(_highest, id);
                building.Sequence = _sequence.TakeNext();
                _savedHighest.SetInt(0, Math.Max(_savedHighest.Int(), id));
                return building;
            }
        }

        public int At(int x, int y) => _grid.UShort(_map.GridCell(x, y) * 2);
        public void SetAt(int x, int y, int id) => _grid.SetUShort(_map.GridCell(x, y) * 2, id);
    }
}
