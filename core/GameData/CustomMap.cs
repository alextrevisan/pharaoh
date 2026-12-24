using System.IO;
using System.Linq;
using System.Text;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Core.GameData
{
    /// <summary>Standalone map: Name.map, with optional title and description in Name.txt.</summary>
    public record CustomMap(string Path, string Title, string Description)
    {
        public static CustomMap[] LoadAll(string directory) =>
            GameFiles.List(directory, ".map").Select(Load).ToArray();

        private static CustomMap Load(string mapPath)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(mapPath);
            string? textPath = GameFiles.FindIgnoreCase(System.IO.Path.GetDirectoryName(mapPath)!, name + ".txt");
            if (textPath == null) return new CustomMap(mapPath, name, "");

            string[] parts = File.ReadAllText(textPath, Encoding.Latin1).ReplaceLineEndings("\n").Split('\n', 2);
            string title = parts[0].Trim().Trim('"');
            return new CustomMap(mapPath, title.Length > 0 ? title : name, parts.Length > 1 ? parts[1].Trim() : "");
        }
    }
}
