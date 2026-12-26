using System.IO;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Brings the saves and settings from the folder where the first versions kept them.</summary>
    public static class OldUserFolder
    {
        private const string Saves = "Save", Arriving = "arriving";
        private static readonly string[] Files = ["settings.json", "game_folder.txt"];

        /// <summary>Copies them to the new folder, only if it has none yet. The old folder stays as it is.</summary>
        public static bool Bring(string old, string current)
        {
            if (Path.GetFullPath(old) == Path.GetFullPath(current) || !HasAny(old) || HasAny(current)) return false;

            // All of it is copied before any of it counts, so a copy that is interrupted starts again the next time.
            string arriving = Path.Combine(current, Arriving);
            if (Directory.Exists(arriving)) Directory.Delete(arriving, recursive: true);
            Directory.CreateDirectory(arriving);
            foreach (string file in Files.Where(file => File.Exists(Path.Combine(old, file))))
                File.Copy(Path.Combine(old, file), Path.Combine(arriving, file));
            bool hasSaves = Directory.Exists(Path.Combine(old, Saves));
            if (hasSaves) Copy(Path.Combine(old, Saves), Path.Combine(arriving, Saves));

            if (hasSaves) Directory.Move(Path.Combine(arriving, Saves), Path.Combine(current, Saves));
            foreach (string file in Directory.GetFiles(arriving)) File.Move(file, Path.Combine(current, Path.GetFileName(file)));
            Directory.Delete(arriving);
            return true;
        }

        private static bool HasAny(string folder) =>
            Directory.Exists(Path.Combine(folder, Saves)) || Files.Any(file => File.Exists(Path.Combine(folder, file)));

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            foreach (string folder in Directory.GetDirectories(from)) Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
