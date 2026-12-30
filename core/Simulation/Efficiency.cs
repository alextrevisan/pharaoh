using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// How much of what they could do the producers of the city have done lately. It is not kept in the saved game: after
    /// loading, it starts from the first day.
    /// </summary>
    internal class Efficiency(CityScene scene)
    {
        private const int Memory = 48; // days that weigh in it

        // The sequence tells whether the number of a building went to another one.
        private readonly Dictionary<int, (int Sequence, int Progress, double Share)> _known = [];

        /// <summary>The people that they send out do the work, and the building itself has nothing to show for it.</summary>
        private static bool WorksOutside(int type) => type is BuildingCatalog.ReedGatherer or BuildingCatalog.WoodCutter or BuildingCatalog.HuntingLodge or BuildingCatalog.FishingWharf;

        private static bool Has(Building building) => !building.IsHouse && !BuildingCatalog.IsFarm(building.Type) && BuildingCatalog.ResourceOf(building.Type) != 0;

        /// <summary>A day went by.</summary>
        public void Measure()
        {
            var producers = scene.City.Buildings().Where(Has).ToArray();
            foreach (int gone in _known.Keys.Except(producers.Select(building => building.Id)).ToArray()) _known.Remove(gone);
            foreach (var building in producers)
            {
                bool isKnown = _known.TryGetValue(building.Id, out var before) && before.Sequence == building.Sequence;
                bool works   = WorksOutside(building.Type) || !isKnown || building.Progress != before.Progress;
                double today = works ? building.Workers * 100.0 / Math.Max(1, scene.Models[building.Type].Employees) : 0;
                _known[building.Id] = (building.Sequence, building.Progress, isKnown ? before.Share + (today - before.Share) / Memory : today);
            }
        }

        /// <summary>In percent, or null if it produces nothing or there was no day to tell yet.</summary>
        public int? Of(Building building) => _known.TryGetValue(building.Id, out var known) && known.Sequence == building.Sequence && Has(building) ? (int)Math.Round(known.Share) : null;
    }
}
