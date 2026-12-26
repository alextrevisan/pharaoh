using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>A city that can be picked on the map: the path it opens, its place and its text (section 144).</summary>
    public record CampaignChoice(int Path, int X, int Y, int Text);

    /// <summary>
    /// A mission of a campaign and what is asked after it. Without a mission, the campaign starts by asking.
    /// </summary>
    public record CampaignStep(int? Mission, int Briefing, int Path, int[] Merges)
    {
        public int Picture { get; init; }
        public int Title { get; init; }
        public CampaignChoice[] Choices { get; init; } = [];

        internal bool IsOn(int path) => Path == 0 || Path == path || Merges.Contains(path);
    }

    public record CampaignSection(string Key, CampaignStep[] Steps)
    {
        /// <summary>The next one on the path that was picked, or null at the end of the campaign.</summary>
        public CampaignStep? After(CampaignStep step, int choice = 0)
        {
            int path = choice < step.Choices.Length ? step.Choices[choice].Path : step.Path;
            return Steps.Skip(Array.IndexOf(Steps, step) + 1).FirstOrDefault(next => next.IsOn(path));
        }

        /// <summary>
        /// Where the family goes on from: the last mission of the campaign that it has won. Null if it has won none of them, or
        /// there is nothing after it, and the campaign starts from its beginning.
        /// </summary>
        public CampaignStep? LastWon(Func<int, bool> isWon) =>
            Steps.LastOrDefault(step => step.Mission is { } mission && isWon(mission)) is { } last && After(last) != null ? last : null;

        /// <summary>Those that may come after it.</summary>
        internal IEnumerable<CampaignStep?> AllAfter(CampaignStep step) =>
            Enumerable.Range(0, Math.Max(step.Choices.Length, 1)).Select(choice => After(step, choice));
    }

    /// <summary>campaign.txt: the names of the missions and the paths of each campaign.</summary>
    public record CampaignFile(string[] Names, CampaignSection[] Sections)
    {
        private const string NamesSection = "MISSION_NAMES";

        public static CampaignFile Parse(string text)
        {
            var names    = new List<string>();
            var sections = new List<(string Key, List<CampaignStep> Steps)>();
            bool inNames = false;

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;

                if (line[0] == '[' && line[^1] == ']')
                {
                    inNames = line[1..^1] == NamesSection;
                    if (!inNames) sections.Add((line[1..^1], []));
                }
                else if (inNames) names.Add(line);
                else if (sections.Count > 0 && line.Split('=', 2) is [var key, var values] && Numbers(values) is { } numbers)
                    Read(sections[^1].Steps, key.Trim(), numbers);
            }

            return new CampaignFile([.. names], [.. sections.Select(section => new CampaignSection(section.Key, [.. section.Steps]))]);
        }

        private static void Read(List<CampaignStep> steps, string key, int[] n)
        {
            switch (key)
            {
                case "mission" when n.Length >= 2:
                    steps.Add(new CampaignStep(n[0], n[1], n.ElementAtOrDefault(3), [.. n.Skip(4)]));
                    break;
                case "choicescreen" when n.Length >= 2:
                    if (steps.Count == 0) steps.Add(new CampaignStep(null, 0, 0, []));
                    steps[^1] = steps[^1] with { Picture = n[0], Title = n[1] };
                    break;
                case "choice" when n.Length >= 4 && steps.Count > 0:
                    steps[^1] = steps[^1] with { Choices = [.. steps[^1].Choices, new CampaignChoice(n[0], n[1], n[2], n[3])] };
                    break;
            }
        }

        private static int[]? Numbers(string values)
        {
            var numbers = new List<int>();
            foreach (string value in values.Split(','))
            {
                if (!int.TryParse(value.Trim(), out int number)) return null;
                numbers.Add(number);
            }
            return [.. numbers];
        }

        public (CampaignSection Section, CampaignStep Step)? Find(int mission)
        {
            foreach (var section in Sections)
                if (section.Steps.FirstOrDefault(step => step.Mission == mission) is { } step) return (section, step);
            return null;
        }

        /// <summary>
        /// Whether the family has come as far as this mission: it has won it or one that leads to it. A campaign follows
        /// from the last missions of the one before it.
        /// </summary>
        public bool IsReached(int mission, Func<int, bool> isWon)
        {
            if (isWon(mission)) return true;
            if (Find(mission) is not var (section, step)) return false;

            if (section.Steps.Any(from => from.Mission is { } won && isWon(won) && section.AllAfter(from).Contains(step))) return true;

            var first = section.Steps[0];
            if (first != step && !(first.Mission == null && section.AllAfter(first).Contains(step))) return false;

            int at = Array.IndexOf(Sections, section);
            return at == 0 || Sections[at - 1].Steps.Any(from => from.Mission is { } won && isWon(won) && Sections[at - 1].AllAfter(from).Contains(null));
        }
    }
}
