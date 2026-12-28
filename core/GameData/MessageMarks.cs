using System.Linq;
using System.Text.RegularExpressions;

namespace Pharaoh.Core.GameData
{
    /// <summary>The marks in the long texts of the original: @L breaks the line and @P starts a paragraph. The others are for whoever shows links and pictures.</summary>
    public static class MessageMarks
    {
        private const string Indent = "        ";

        /// <summary>The text in lines, with the links and pictures still marked.</summary>
        public static string ToLines(string marked)
        {
            string text = marked.Replace("\n", string.Empty).Replace("@L", "\n").Replace("@P", "\n" + Indent);
            // The marks often come together, but the text never has more than one blank line.
            return Regex.Replace(string.Join("\n", text.Split('\n').Select(line => line.TrimEnd())), "\n{3,}", "\n\n").Trim('\n');
        }
    }
}
