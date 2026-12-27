using System;
using System.IO;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>The videos of a copy of the original: an installed game, a CD or the image of one. Their narration is in its language.</summary>
    public static class EditionVideos
    {
        private const string Folder = "BINKS/High/";

        /// <summary>The name of the file. On the CD it may be the short one of old systems, such as INTRO_~1.BIK.</summary>
        private static string[] NamesOf(string video) => [$"{Folder}{video}_big.bik", $"{Folder}{$"{video}_big"[..6]}~1.bik"];

        /// <summary>Copies those that are there, one by one, and says when each is complete. The folder has nothing half done.</summary>
        /// <param name="from">A folder, or the image of a CD.</param>
        /// <param name="goesOn">Asked before each one.</param>
        public static void Copy(string from, string[] videos, string to, Func<bool> goesOn, Action<string> onCopied)
        {
            using var disc = Directory.Exists(from) ? null : DiscImage.Open(from);
            foreach (string video in videos)
            {
                if (!goesOn()) return;
                string whole = Path.Combine(to, video + ".bik"), part = whole + ".part";
                try
                {
                    if (!CopyOne(from, disc, video, part)) continue;
                    File.Move(part, whole, overwrite: true);
                }
                finally
                {
                    File.Delete(part);
                }
                onCopied(whole);
            }
        }

        /// <summary>Whether the copy has any of them.</summary>
        public static bool AreIn(string from, string[] videos)
        {
            if (Directory.Exists(from)) return videos.Any(video => InFolder(from, video) != null);
            using var disc = DiscImage.Open(from);
            return disc != null && videos.SelectMany(NamesOf).Any(disc.Has);
        }

        private static string? InFolder(string folder, string video) => NamesOf(video).Select(name => GameInstall.Resolve(folder, name)).FirstOrDefault(File.Exists);

        private static bool CopyOne(string from, DiscImage? disc, string video, string to)
        {
            if (disc == null)
            {
                if (InFolder(from, video) is not { } file) return false;
                using Stream source = File.OpenRead(file), copy = File.Create(to); // without the read-only mark that files of a CD have
                source.CopyTo(copy);
                return true;
            }
            if (NamesOf(video).FirstOrDefault(disc.Has) is not { } name) return false;
            using var target = File.Create(to);
            return disc.CopyTo(name, target);
        }
    }
}
