using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>One text of the original: where it is, what it says in English, and in another language.</summary>
    public sealed record TranslatedText(string Place, string English, string Translated);

    /// <summary>Reads .po files with the texts of the original, each one with its place as the context.</summary>
    public static class TranslationFile
    {
        /// <summary>All the texts with a place. Whatever else the file has is left out.</summary>
        public static IEnumerable<TranslatedText> Read(string content)
        {
            var parts   = new Dictionary<string, StringBuilder>();
            string last = string.Empty;
            foreach (string line in content.ReplaceLineEndings("\n").Split('\n').Append(string.Empty))
            {
                int quote = line.IndexOf('"');
                if (line.StartsWith('#')) continue;
                if (quote < 0 || line.StartsWith("msgctxt"))
                {
                    if (Of("msgctxt") is { Length: > 0 } place) yield return new TranslatedText(place, Of("msgid"), Of("msgstr"));
                    parts.Clear();
                }
                if (quote < 0) continue;
                if (quote > 0) parts[last = line[..quote].Trim()] = new StringBuilder();
                if (parts.TryGetValue(last, out var text) && line.TrimEnd().Length > quote + 1) text.Append(Unquote(line.TrimEnd()[(quote + 1)..^1]));
            }

            string Of(string part) => parts.TryGetValue(part, out var text) ? text.ToString() : string.Empty;
        }

        private static string Unquote(string text)
        {
            var plain = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
                plain.Append(text[i] != '\\' || i + 1 == text.Length ? text[i] : text[++i] switch { 'n' => '\n', 't' => '\t', var other => other });
            return plain.ToString();
        }
    }
}
