using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The texts of a copy of the original, by their place: "text/section/line", "message/number/part", "event/name" and "mission/number".
    /// It may be an installed game, a CD or the image of one.
    /// </summary>
    public sealed class Edition
    {
        private const string Texts = "Pharaoh_Text.eng", Messages = "Pharaoh_MM.eng", Events = "eventmsg.txt", Campaign = "campaign.txt", List = "data1.hdr", Data = "data1.cab";
        private const int Flags = 307; // the section that is not for people: what each mission keeps from the one before
        private static readonly string[] Parts = ["title", "caption", "text"];

        /// <summary>In the order of the files.</summary>
        public IReadOnlyDictionary<string, string> All { get; }

        private Edition(Dictionary<string, string> all) => All = all;

        public static string TextPlace(int section, int line)    => $"text/{section}/{line}";
        public static string MessagePlace(int number, int part) => $"message/{number}/{Parts[part]}";
        public static string EventPlace(string name)             => $"event/{name}";
        public static string MissionPlace(int number)            => $"mission/{number}";

        /// <param name="path">A folder, or the image of a CD.</param>
        /// <returns>Its texts, or null if the game is not there.</returns>
        public static Edition? Open(string path)
        {
            if (Directory.Exists(path)) return From(name => GameInstall.Resolve(path, name) is { } file && File.Exists(file) ? File.ReadAllBytes(file) : null);
            if (!File.Exists(path)) return null;
            using var disc = DiscImage.Open(path);
            return disc == null ? null : From(disc.Find);
        }

        /// <summary>The files are there by themselves, or in the cabinet of the installer.</summary>
        private static Edition? From(Func<string, byte[]?> find)
        {
            if (find(Texts) == null && find(List) is { } list && find(Data) is { } data)
                if (InstallerCabinet.Open(list, data) is { } cabinet) find = cabinet.Find;
            if (find(Texts) is not { } texts || CompiledTexts.ReadSections(texts) is not { } sections) return null;

            var all     = new Dictionary<string, string>();
            bool isOld  = FirstEdition.Is(sections);
            foreach (var (section, lines) in sections.OrderBy(each => each.Key))
                for (int i = 0; i < lines.Length; i++)
                    if ((isOld ? FirstEdition.LineNow(section, i, lines.Length) : i) is var line and >= 0) Add(TextPlace(section, line), lines[i]);
            foreach (var (number, message) in (find(Messages) is { } file ? CompiledTexts.ReadMessages(file) : null) ?? [])
                for (int part = 0; part < message.Length; part++) Add(MessagePlace(number, part), message[part]);
            if (find(Events) is { } events)
                foreach (var (name, phrase) in EventPhrases.Parse(CompiledTexts.Letters.GetString(events)).All) Add(EventPlace(name), phrase);
            if (find(Campaign) is { } campaign)
            {
                var names = CampaignFile.Parse(CompiledTexts.Letters.GetString(campaign)).Names;
                for (int i = 0; i < names.Length; i++) Add(MissionPlace(i), names[i]);
            }
            return new Edition(all);

            void Add(string place, string text)
            {
                if (!string.IsNullOrWhiteSpace(text)) all[place] = text.TrimEnd();
            }
        }

        private static HashSet<string> ValuesOf(string text) => [.. Regex.Matches(text, @"\[\w+\]").Select(match => match.Value)];

        /// <summary>Whether both say the same, or almost.</summary>
        public bool IsSameLanguageAs(Edition other)
        {
            var both = All.Where(each => other.All.ContainsKey(each.Key)).ToArray();
            return both.Length > 0 && both.Count(each => other.All[each.Key] == each.Value) > both.Length / 2;
        }

        /// <summary>
        /// The texts of this one with those that another has for them, in the same order. Those that it lacks are empty, or as they were,
        /// and so are those that need a value which this one does not give.
        /// </summary>
        public IEnumerable<TranslatedText> With(Edition other, IReadOnlyDictionary<string, string> before) => All
            .Where(each => Regex.IsMatch(each.Value, @"\p{L}{2}") && !each.Key.StartsWith(TextPlace(Flags, 0)[..^1]))
            .Select(each => new TranslatedText(each.Key, each.Value, other.All.GetValueOrDefault(each.Key) is { } said && ValuesOf(said).IsSubsetOf(ValuesOf(each.Value)) ? said : before.GetValueOrDefault(each.Key, string.Empty)));
    }
}
