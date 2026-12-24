using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Images of the small houses. Each pair of levels takes six: two 1x1 variants for each level and then a
    /// 2x2 one for each.
    /// </summary>
    public static class HouseImages
    {
        private const int First = 748, PerPair = 6;
        /// <summary>Beyond these levels houses are always larger.</summary>
        private const int SmallLevels = 10;

        public static IEnumerable<GameImage> All =>
            Enumerable.Range(First, SmallLevels / 2 * PerPair).Select(index => new GameImage("Pharaoh_General", index));

        public static GameImage For(int level, int size, byte random)
        {
            int start = First + level / 2 * PerPair;
            return new GameImage("Pharaoh_General", size == 1 ? start + level % 2 * 2 + (random & 1) : start + 4 + level % 2);
        }

        public static bool Contains(GameImage? image) =>
            image is { Archive: "Pharaoh_General", Index: >= First and < First + SmallLevels / 2 * PerPair };
    }
}
