using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>One text of the original: where it is, what it says in English, and in another language.</summary>
    public sealed record TranslatedText(string Place, string English, string Translated);

    /// <summary>Reads and writes .po files with the texts of the original, each one with its place as the context.</summary>
    public static class TranslationFile
    {
        public static void Write(TextWriter file, string language, IEnumerable<TranslatedText> texts)
        {
            file.Write($"msgid \"\"\nmsgstr \"\"\n\"Language: {language}\\n\"\n\"Content-Type: text/plain; charset=UTF-8\\n\"\n\"Content-Transfer-Encoding: 8bit\\n\"\n");
            foreach (var text in texts) file.Write($"\nmsgctxt {Quote(text.Place)}\nmsgid {Quote(text.English)}\nmsgstr {Quote(text.Translated)}\n");
        }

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

        private static string Quote(string text) =>
            $"\"{text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", string.Empty).Replace("\n", "\\n").Replace("\t", "\\t")}\"";

        private static string Unquote(string text)
        {
            var plain = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
                plain.Append(text[i] != '\\' || i + 1 == text.Length ? text[i] : text[++i] switch { 'n' => '\n', 't' => '\t', var other => other });
            return plain.ToString();
        }
    }
}
