using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>An image by .sg3 file (without extension) and index in it, as in vfs:// addresses.</summary>
    public readonly record struct GameImage(string Archive, int Index)
    {
        // The original numbers the images of all files in sequence, and the maps store that number.
        // These are the files the maps use: first and last number, and what is missing to get the index.
        private static readonly (string Archive, int First, int Last, int Offset)[] Archives =
        [
            ("Pharaoh_General", 11907, 14452, 11707),
            ("Pharaoh_Terrain", 14453, 15767, 14253),
            ("Expansion",       23388, 23935, 23188),
            // The images of the monument of the city, over the last ones of the file before.
            ("mastaba",         23936, 24163, 23736),
        ];

        /// <summary>Null if the number does not belong to one of the known files.</summary>
        public static GameImage? FromNumber(long number)
        {
            var found = Archives.FirstOrDefault(a => number >= a.First && number <= a.Last);
            return found.Archive == null ? null : new GameImage(found.Archive, (int)number - found.Offset);
        }

        /// <summary>The opposite of <see cref="FromNumber"/>. The file must be one of the known ones.</summary>
        public int ToNumber()
        {
            string archive = Archive;
            return Index + Archives.First(a => a.Archive == archive).Offset;
        }

        // Open water: 6 frames in Pharaoh_Terrain, interleaved with the shores, which are still.
        private const int WaterFirst  = 1057;
        private const int WaterStep   = 15;
        private const int WaterFrames = 6;

        /// <summary>The frames of the animation starting at this image, or just the image if it is not animated.</summary>
        public IReadOnlyList<GameImage> Frames()
        {
            int offset = Index - WaterFirst;
            if (Archive != "Pharaoh_Terrain" || offset < 0 || offset % WaterStep != 0 || offset / WaterStep >= WaterFrames) return [this];

            int start = offset / WaterStep;
            return Enumerable.Range(start, WaterFrames)
                .Select(frame => new GameImage("Pharaoh_Terrain", WaterFirst + frame % WaterFrames * WaterStep)).ToArray();
        }

        public static bool IsTerrain(long number) => FromNumber(number) is { Archive: "Pharaoh_Terrain" };
    }
}
