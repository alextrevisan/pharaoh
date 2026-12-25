using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Images of a space of a storage yard: empty, or with one to four loads of each resource.</summary>
    internal static class StorageImages
    {
        private const string Archive = "Pharaoh_General";
        private const int Empty = 1370, LoadsPerSpace = 4, Load = 100, Resources = 30;

        public static readonly GameImage Free = new(Archive, Empty);

        public static GameImage For(int resource, int amount) =>
            amount <= 0 ? Free : new GameImage(Archive, Empty + LoadsPerSpace * (resource - 1) + (amount + Load - 1) / Load);

        public static IEnumerable<GameImage> All => Enumerable.Range(Empty, Resources * LoadsPerSpace + 1).Select(index => new GameImage(Archive, index));
    }
}
