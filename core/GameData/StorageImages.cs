using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Images of a space of a storage yard: empty, or with one to four loads of each resource.</summary>
    internal static class StorageImages
    {
        private const string Archive = "Pharaoh_General", Expansion = "Expansion";
        private const int Empty = 1370, LoadsPerSpace = 4, Load = 100, Resources = 30;
        // The last resources came with the expansion, and so did their images.
        private const int FirstOfExpansion = 243, OfExpansion = 5;

        public static readonly GameImage Free = new(Archive, Empty);

        public static GameImage For(int resource, int amount)
        {
            if (amount <= 0) return Free;
            int loads = (amount + Load - 1) / Load;
            return resource > Resources
                ? new GameImage(Expansion, FirstOfExpansion + LoadsPerSpace * (resource - Resources - 1) + loads - 1)
                : new GameImage(Archive, Empty + LoadsPerSpace * (resource - 1) + loads);
        }

        public static IEnumerable<GameImage> All => Enumerable.Range(Empty, Resources * LoadsPerSpace + 1).Select(index => new GameImage(Archive, index))
            .Concat(Enumerable.Range(FirstOfExpansion, OfExpansion * LoadsPerSpace).Select(index => new GameImage(Expansion, index)));
    }
}
