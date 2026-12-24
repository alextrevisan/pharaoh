using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Images of what is left of a building. Which one depends on the random number of the cell.</summary>
    internal static class Ruins
    {
        private const string Archive = "Pharaoh_Terrain";
        private const int FirstBurning = 660, BurningFrames = 9, BurningKinds = 4, FirstRubble = 704, RubbleKinds = 8;

        public static GameImage Burning(int random) => new(Archive, FirstBurning + BurningFrames * (random & (BurningKinds - 1)));
        public static GameImage Rubble(int random) => new(Archive, FirstRubble + (random & (RubbleKinds - 1)));

        public static IEnumerable<GameImage> Images =>
            Enumerable.Range(0, BurningKinds).Select(Burning).Concat(Enumerable.Range(0, RubbleKinds).Select(Rubble));
    }
}
