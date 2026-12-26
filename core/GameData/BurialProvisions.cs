using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>What a mission wants to be buried with the dead, and what was sent so far, in loads.</summary>
    public class BurialProvisions
    {
        private const int NeededAt = 1296, SentAt = 1440;
        // The raw materials that never go to a tomb, although a map might ask for them.
        private static readonly HashSet<int> Kinds = [1, 8, 10, 13, 15, 17, 18, 19, 20, 23, 24, 25, 26, 28, 30];
        // These weigh less in the rating, for each load of them.
        private static readonly HashSet<int> Light = [1, 8, 18, 20, 24, 25, 26, 30];

        private readonly byte[] _scenario;

        internal BurialProvisions(byte[] scenario) => _scenario = scenario;

        /// <summary>The resources that the mission asks for.</summary>
        public IEnumerable<int> Asked => Kinds.Order().Where(resource => Needed(resource) > 0);

        public int Needed(int resource) => BitConverter.ToInt32(_scenario, NeededAt + resource * sizeof(int));
        public int Sent(int resource)   => BitConverter.ToInt32(_scenario, SentAt + resource * sizeof(int));
        public int Missing(int resource) => Math.Max(0, Needed(resource) - Sent(resource));

        internal void Add(int resource, int loads) =>
            BitConverter.TryWriteBytes(_scenario.AsSpan(SentAt + resource * sizeof(int)), Sent(resource) + loads);

        /// <summary>The resources that something was sent of.</summary>
        internal IEnumerable<int> Buried => Kinds.Order().Where(resource => Sent(resource) > 0);

        /// <summary>Nothing is missing. A mission without them is always so.</summary>
        public bool AreComplete => Asked.All(resource => Missing(resource) == 0);

        /// <summary>What they add to the points of the monuments.</summary>
        internal int Points => Asked.Sum(resource => Sent(resource) / (Light.Contains(resource) ? 32 : 16));
    }
}
