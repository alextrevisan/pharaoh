using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Reads the files of the install once, for the system to have them in memory when the game needs them. An old or
    /// external disk takes seconds to wake up, and the game would stop for that long at the first message with a picture.
    /// </summary>
    public static class ReadAhead
    {
        // The pictures stop the game when they are late, and the music is what matters least.
        private static readonly string[] Folders = ["Data", "Audio/Wavs", "Audio/Ambient", "Audio/Voice", "Audio/Music"];
        private const int BlockSize = 1 << 18;

        public static IEnumerable<string> Files(string root) =>
            Directory.EnumerateFiles(root, "*.txt").Concat(Folders.Select(folder => GameInstall.Resolve(root, folder)).OfType<string>()
                .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)));

        /// <summary>Reads everything, unless it is told to stop. Returns how many bytes there were.</summary>
        public static long Run(string root, CancellationToken stop)
        {
            long total = 0;
            var block = new byte[BlockSize];
            foreach (string file in stop.IsCancellationRequested ? [] : Files(root))
            {
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 0, FileOptions.SequentialScan);
                    for (int read; !stop.IsCancellationRequested && (read = stream.Read(block)) > 0;) total += read;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Whoever needs the file will tell.
                }
                if (stop.IsCancellationRequested) break;
            }
            return total;
        }
    }
}
