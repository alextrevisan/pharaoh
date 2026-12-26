using System.IO;

namespace Pharaoh.Core.GameData
{
    /// <summary>Keeps the last ones of a game that is saved again and again under the same name.</summary>
    public static class SaveRotation
    {
        /// <summary>The name of an older one, from 1 for the one just before.</summary>
        public static string NameOf(string path, int age) =>
            age == 0 ? path : Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, $"{Path.GetFileNameWithoutExtension(path)}_{age}{Path.GetExtension(path)}");

        /// <summary>Makes each one older, before another is written. The oldest of them goes.</summary>
        public static void MakeRoom(string path, int count)
        {
            for (int age = count - 1; age > 0; age--)
                if (File.Exists(NameOf(path, age - 1))) File.Move(NameOf(path, age - 1), NameOf(path, age), overwrite: true);
        }
    }
}
