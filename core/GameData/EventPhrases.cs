using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Pharaoh.Core.GameData
{
    /// <summary>What the news of an event mention. The city is a line of the texts with their names, or -1.</summary>
    public readonly record struct EventFacts(int Item, int Amount, int Months, int City);

    /// <summary>Reads eventmsg.txt, with the news of the events: each line has a name and a text between quotes.</summary>
    public sealed class EventPhrases
    {
        // The original numbers them by the order of the file, but with the other ways of giving a reason after all the rest,
        // and then the praise for the monuments and what comes after it.
        private static readonly Regex OtherReason = new("reason(_[PCID])?_[BC]$", RegexOptions.IgnoreCase);
        private static readonly Regex Last = new("congratulations|troopcarryover|pyramid_", RegexOptions.IgnoreCase);

        private readonly Dictionary<string, string> _phrases;
        private readonly string[] _names;

        private EventPhrases(Dictionary<string, string> phrases)
        {
            _phrases = phrases;
            _names   = phrases.Keys.OrderBy(name => OtherReason.IsMatch(name) ? 1 : Last.IsMatch(name) ? 2 : 0).ToArray();
        }

        /// <summary>The number of a phrase in the saved games, or -1.</summary>
        public int NumberOf(string name) => Array.FindIndex(_names, each => each.Equals(name, StringComparison.OrdinalIgnoreCase));

        public string NameOf(int number) => _names.ElementAtOrDefault(number) ?? string.Empty;

        public static EventPhrases Parse(string content)
        {
            var phrases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in Regex.Matches(content, "^PHRASE_(\\w+)[^\"\r\n]*\"([^\"\r\n]*)\"", RegexOptions.Multiline))
                phrases.TryAdd(match.Groups[1].Value, match.Groups[2].Value.Trim());
            return new EventPhrases(phrases);
        }

        /// <summary>The same ones, with the same numbers, in another language. Those that it does not have stay as they are.</summary>
        public EventPhrases In(Func<string, string?> translate) =>
            new(_phrases.ToDictionary(each => each.Key, each => translate(each.Key) ?? each.Value, StringComparer.OrdinalIgnoreCase));

        /// <summary>Each one by its name.</summary>
        public IReadOnlyDictionary<string, string> All => _phrases;

        public string this[string name] => _phrases.GetValueOrDefault(name, string.Empty);

        /// <summary>Replaces the words between brackets. Those with no value go away.</summary>
        public static string Fill(string phrase, IReadOnlyDictionary<string, string> values)
        {
            string text = Regex.Replace(phrase, @"\[(\w+)\]", match => values.GetValueOrDefault(match.Groups[1].Value, string.Empty));
            text = Regex.Replace(text, @"\s+", " ").Replace(" ,", ",").Trim();
            return Regex.Replace(text, @",(?=\S)", ", ");
        }
    }

    /// <summary>
    /// Reads "auto reason phrases.txt": for each event that causes another, by line, and each event that may be caused, by
    /// column, how to tell that one led to the other.
    /// </summary>
    public sealed class EventReasons
    {
        private readonly Dictionary<int, int[]> _rows;

        private EventReasons(Dictionary<int, int[]> rows) => _rows = rows;

        public static EventReasons Parse(string content) => new(Regex.Matches(content, @"^(\d+),[^{\r\n]*\{,([\d,]*)\}", RegexOptions.Multiline)
            .GroupBy(match => int.Parse(match.Groups[1].Value))
            .ToDictionary(row => row.Key, row => row.First().Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray()));

        /// <summary>0 for because, 1 for by the way, 2 for although. Others have nothing to say.</summary>
        public int For(int cause, int effect) => _rows.TryGetValue(cause, out var row) && effect >= 0 && effect < row.Length ? row[effect] : 3;
    }
}
