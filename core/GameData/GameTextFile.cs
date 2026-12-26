using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Reads Pharaoh_Text.txt, divided into "*N ----" sections.</summary>
    public static class GameTextFile
    {
        /// <summary>Non-empty lines of the section, in file order. Empty if it does not exist.</summary>
        /// <summary>All the sections at once, by number.</summary>
        public static Dictionary<int, string[]> ReadSections(string content)
        {
            var sections = new Dictionary<int, List<string>>();
            List<string>? current = null;
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n'))
            {
                if (line.Length > 1 && line[0] == '*' && char.IsAsciiDigit(line[1]))
                {
                    current = [];
                    // Only the first one with each number counts.
                    if (int.TryParse(string.Concat(line.Skip(1).TakeWhile(char.IsAsciiDigit)), out int number)) sections.TryAdd(number, current);
                }
                else if (!string.IsNullOrWhiteSpace(line)) current?.Add(line.TrimEnd());
            }
            return sections.ToDictionary(section => section.Key, section => section.Value.ToArray());
        }

        public static string[] ReadSection(string content, int section)
        {
            var lines = new List<string>();
            bool inside = false;
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n'))
            {
                if (line.Length > 1 && line[0] == '*' && char.IsAsciiDigit(line[1]))
                {
                    if (inside) break;
                    string digits = string.Concat(line.Skip(1).TakeWhile(char.IsAsciiDigit));
                    inside = int.TryParse(digits, out int number) && number == section;
                }
                else if (inside && !string.IsNullOrWhiteSpace(line))
                {
                    lines.Add(line.TrimEnd());
                }
            }
            return lines.ToArray();
        }
    }
}
