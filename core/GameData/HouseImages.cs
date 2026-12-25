using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Images of the houses, by pairs of levels. The small ones have two variants for each level and then a merged 2x2
    /// one for each. Residences have only the variants, and the larger houses a single image.
    /// </summary>
    public static class HouseImages
    {
        private const string Archive = "Pharaoh_General";
        private const int First = 748, PerSmallPair = 6, Residences = 778, Manors = 786, Count = 44;
        private const int FirstResidence = 10, FirstManor = 14;

        public static IEnumerable<GameImage> All => Enumerable.Range(First, Count).Select(index => new GameImage(Archive, index));

        public static GameImage For(int level, bool isMerged, byte random)
        {
            int start = First + level / 2 * PerSmallPair, variant = random & 1;
            return new GameImage(Archive, level switch
            {
                >= FirstManor     => Manors + level - FirstManor,
                >= FirstResidence => Residences + (level - FirstResidence) * 2 + variant,
                _                 => isMerged ? start + 4 + level % 2 : start + level % 2 * 2 + variant,
            });
        }

        public static bool Contains(GameImage? image) => image is { Archive: Archive, Index: >= First and < First + Count };
    }
}
