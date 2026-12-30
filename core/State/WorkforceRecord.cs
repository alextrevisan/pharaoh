using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>Who works in the city, in which sector and for how much.</summary>
    public sealed class WorkforceRecord
    {
        public const int Sectors = 9;

        // Each sector: workers needed and employed, houses found, buildings and priority.
        private const int SectorsAt = 29956, SectorSize = 20, EmployedInAt = 4, PriorityAt = 16;
        // Those who are able to work, after the percentage of them who do, and before how many that makes.
        private const int AbleAt = 29948;
        // Those who have a job, those who do not, their percentage, twice, and how many workers are missing.
        private const int EmployedAt = 30156;
        private const int HighestWages = 100;

        private readonly byte[] _data;

        internal WorkforceRecord(byte[] data) => _data = data;

        private static int PlaceOf(Sector sector) => SectorsAt + (int)sector * SectorSize;

        /// <summary>From 1, served first, to 9; 0 if the player did not choose.</summary>
        public int PriorityOf(Sector sector) => _data.Int(PlaceOf(sector) + PriorityAt);

        /// <summary>Puts a sector at that place, or at none if it is zero. The others make room and leave no gaps.</summary>
        internal void SetPriority(Sector sector, int priority)
        {
            int before = PriorityOf(sector);
            if (priority == before) return;
            // It goes after the one that has the place now if it comes from an earlier one.
            int side  = before == 0 || priority < before ? -1 : 1;
            var order = Enumerable.Range(0, Sectors).Select(each => (Sector)each)
                .Select(each => (Sector: each, Priority: each == sector ? priority : PriorityOf(each)))
                .Where(each => each.Priority > 0)
                .OrderBy(each => each.Priority).ThenBy(each => each.Sector == sector ? side : 0).Select(each => each.Sector).ToList();
            for (int i = 0; i < Sectors; i++) _data.SetInt(PlaceOf((Sector)i) + PriorityAt, order.IndexOf((Sector)i) + 1);
        }

        public int NeededIn(Sector sector)   => _data.Int(PlaceOf(sector));
        public int EmployedIn(Sector sector) => _data.Int(PlaceOf(sector) + EmployedInAt);

        internal void SetSector(Sector sector, int needed, int employed, int houses, int buildings)
        {
            int at = PlaceOf(sector);
            foreach (int value in new[] { needed, employed, houses, buildings })
            {
                _data.SetInt(at, value);
                at += 4;
            }
        }

        /// <summary>What ten workers get in a year.</summary>
        public int Wages { get => _data.Int((int)PeopleFact.Wages); set => _data.SetInt((int)PeopleFact.Wages, Math.Clamp(value, 0, HighestWages)); }
        /// <summary>What they get in the rest of the kingdom.</summary>
        public int UsualWages { get => _data.Int((int)PeopleFact.UsualWages); internal set => _data.SetInt((int)PeopleFact.UsualWages, value); }

        internal void Set(int able, int serving, int workforce, int employed, int needed)
        {
            int unemployed = workforce - employed, share = workforce > 0 ? unemployed * 100 / workforce : 0;
            _data.SetInt(AbleAt - 4, serving);
            _data.SetInt(AbleAt, able);
            _data.SetInt(AbleAt + 4, workforce);
            _data.SetInt(EmployedAt, employed);
            _data.SetInt(EmployedAt + 4, unemployed);
            _data.SetInt(EmployedAt + 8, share);
            _data.SetInt(EmployedAt + 12, share);
            _data.SetInt(EmployedAt + 16, needed - employed);
        }

        /// <summary>All who may work, with a job or not.</summary>
        public int Total      => _data.Int(AbleAt + 4);
        public int Employed   => _data.Int(EmployedAt);
        public int Unemployed => _data.Int(EmployedAt + 4);
        /// <summary>Percentage of the workforce.</summary>
        public int Unemployment => _data.Int(EmployedAt + 8);
        /// <summary>Workers that the open buildings still lack.</summary>
        public int Missing    => _data.Int(EmployedAt + 16);
    }
}
