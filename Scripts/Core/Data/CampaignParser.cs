using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Text;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core.Data;

/// <summary>
/// Parses campaign.txt and Pharaoh_MM.txt from the original game files.
/// Paths are relative to the game folder (see GameFolder).
/// </summary>
public static class CampaignParser
{
    // Ordered list of which campaign sections belong to Pharaoh vs Cleopatra
    public static readonly string[] PharaohSections    = ["PREDYNASTIC_PERIOD", "ARCHAIC_PERIOD", "OLD_KINGDOM", "MIDDLE_KINGDOM", "NEW_KINGDOM"];
    public static readonly string[] CleopatraSections  = ["VALLEY_OF_THE_KINGS", "RAMSES_II", "ANCIENT_CONQUERORS", "CLEOPATRAS_ALEXANDRIA"];

    private static readonly Dictionary<string, string> DisplayNames = new()
    {
        ["PREDYNASTIC_PERIOD"]   = "Predynastic Period",
        ["ARCHAIC_PERIOD"]       = "Archaic Period",
        ["OLD_KINGDOM"]          = "Old Kingdom",
        ["MIDDLE_KINGDOM"]       = "Middle Kingdom",
        ["NEW_KINGDOM"]          = "New Kingdom",
        ["VALLEY_OF_THE_KINGS"]  = "Valley of the Kings",
        ["RAMSES_II"]            = "Ramses II",
        ["ANCIENT_CONQUERORS"]   = "Ancient Conquerors",
        ["CLEOPATRAS_ALEXANDRIA"] = "Cleopatra's Capital",
    };

    /// <summary>Main text without the marks, and as in the file.</summary>
    public record MmBriefing(string Title, string Caption, string MainText, string Marked, int Kind)
    {
        public MmLayout Layout { get; init; } = new(0, 0, 0, 0, 0);
    }

    /// <summary>What kind of window the message has, its height on the screen and its size, in blocks of 16 pixels, and the picture beside the title.</summary>
    public record MmLayout(int Window, int Top, int Width, int Height, int Picture)
    {
        /// <summary>The number of the drawing that takes the top half of the window, or 0. Others have videos that are not in every copy of the game.</summary>
        public int Drawing { get; init; }
    }
    public record CampaignTextInfo(string Name, string Subtitle, string Description, string SelectionText);

    // --- Public API -------------------------------------------------------

    public static MissionDef[] BuildMissions(
        string[] names,
        CampaignSection[] sections,
        Dictionary<int, MmBriefing> briefings)
    {
        // Build missionId → mmId map (first occurrence wins)
        var mmMap = new Dictionary<int, int>();
        foreach (var section in sections)
            foreach (var step in section.Steps)
                if (step.Mission is { } mission) mmMap.TryAdd(mission, step.Briefing);

        var missions = new MissionDef[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            MmBriefing b = mmMap.TryGetValue(i, out var mmId) && briefings.TryGetValue(mmId, out var entry) ? entry : null;
            missions[i] = new MissionDef(i, names[i], b?.Title ?? names[i], b?.Caption ?? string.Empty, b?.MainText ?? string.Empty);
        }
        return missions;
    }

    public static CampaignDef[] BuildCampaigns(
        CampaignSection[] sections,
        string[] sectionKeys,
        MissionDef[] missions,
        Dictionary<string, CampaignTextInfo> campaignTexts,
        ref int nextId)
    {
        var result = new List<CampaignDef>();
        foreach (var key in sectionKeys)
        {
            var section = Array.Find(sections, s => s.Key == key);
            if (section == null) continue;

            // Deduplicate mission IDs preserving order
            var seen      = new HashSet<int>();
            var missionIds = new List<int>();
            foreach (var step in section.Steps)
                if (step.Mission is { } mission && seen.Add(mission)) missionIds.Add(mission);

            var displayName = DisplayNames.GetValueOrDefault(key, key);
            
            // Try to find the localized texts
            string subtitle = string.Empty;
            string desc = string.Empty;
            string selection = string.Empty;

            if (campaignTexts.TryGetValue(displayName, out var info))
            {
                subtitle = info.Subtitle;
                desc = info.Description;
                selection = info.SelectionText;
            }
            else
            {
                // Fallback: Use the first mission's description as the campaign teaser
                desc = missionIds.Count > 0 ? missions[missionIds[0]].Description : string.Empty;
            }

            result.Add(new CampaignDef(nextId++, key, displayName, subtitle, desc, selection, [.. missionIds]));
        }
        return [.. result];
    }

    // --- Pharaoh_Text.txt parser ------------------------------------------

    public static Dictionary<string, CampaignTextInfo> ParseCampaignDescriptions(string path)
    {
        var result = new Dictionary<string, CampaignTextInfo>();
        var lines = ReadLinesLatin1(path);
        if (lines.Length == 0) return result;

        bool inCampaigns = false;
        
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("*294"))
            {
                inCampaigns = true;
                continue;
            }

            if (!inCampaigns) continue;

            // Stop if we hit another section marker
            if (line.StartsWith('*') && !line.StartsWith("*294"))
                break;

            if (string.IsNullOrWhiteSpace(line) || line == "Begin") continue;

            // Each campaign has exactly 4 lines in the text file:
            // 1. Name
            // 2. Short Summary/Subtitle
            // 3. Main Description (Long)
            // 4. Warning/Status text
            
            string name = line;
            string subtitle  = (i + 1 < lines.Length) ? lines[++i].Trim() : "";
            string desc      = (i + 1 < lines.Length) ? lines[++i].Trim() : "";
            string selection = (i + 1 < lines.Length) ? lines[++i].Trim() : "";

            result[name] = new CampaignTextInfo(name, subtitle, desc, selection);
            
            // If we reached the end of the campaign blocks
            if (selection == "Cleopatra") break;
        }

        return result;
    }

    private static bool IsKnownCampaignName(string name)
    {
        foreach (var dn in DisplayNames.Values)
            if (dn == name) return true;
        return false;
    }

    // --- Pharaoh_MM.txt parser --------------------------------------------

    public static Dictionary<int, MmBriefing> ParseMmFile(string path)
    {
        var result = new Dictionary<int, MmBriefing>();
        var lines = ReadLinesLatin1(path);

        int  section      = -1;
        string title      = string.Empty;
        string caption    = string.Empty;
        var mainBuf       = new StringBuilder();
        bool inMain       = false;
        int  kind         = 0;
        MmLayout layout   = new(0, 0, 0, 0, 0);

        void CommitSection()
        {
            if (section >= 0)
                result[section] = new MmBriefing(title, caption, CleanText(mainBuf.ToString()), mainBuf.ToString(), kind) { Layout = layout };
        }

        foreach (var line in lines)
        {
            // Multi-line MAIN_TEXT continuation
            if (inMain)
            {
                mainBuf.Append('\n').Append(line);
                if (line.TrimEnd().EndsWith('"'))
                {
                    // Strip the closing quote
                    mainBuf.Remove(mainBuf.Length - 1, 1);
                    inMain = false;
                }
                continue;
            }

            // New section header: *<digits>[anything]
            if (line.Length > 1 && line[0] == '*' && char.IsDigit(line[1]))
            {
                CommitSection();

                int i = 1;
                while (i < line.Length && char.IsDigit(line[i])) i++;
                section = int.Parse(line[1..i]);
                title    = string.Empty;
                caption  = string.Empty;
                kind     = 0;
                layout   = new MmLayout(0, 0, 0, 0, 0);
                mainBuf.Clear();
                continue;
            }

            if (section < 0) continue;

            if (line.StartsWith("TYPE=") && Regex.Match(line, @"SUB_TYPE=(\d+)") is { Success: true } match)
            {
                kind = int.Parse(match.Groups[1].Value);
                layout = layout with { Window = NumberIn(line, "TYPE") };
            }
            else if (line.StartsWith("BOX_X="))
            {
                layout = layout with { Top = NumberIn(line, "BOX_Y"), Width = NumberIn(line, "BOX_W"), Height = NumberIn(line, "BOX_H") };
            }
            else if (line.StartsWith("ANIMATION="))
            {
                layout = layout with { Drawing = Regex.Match(line, "\"@(\\d+)\"") is { Success: true } drawing ? int.Parse(drawing.Groups[1].Value) : 0 };
            }
            else if (line.StartsWith("PIC1="))
            {
                layout = layout with { Picture = NumberIn(line, "PIC1") };
            }
            else if (line.StartsWith("TITLE_TEXT="))
            {
                title = ExtractQuotedValue(line["TITLE_TEXT=".Length..]);
            }
            else if (line.StartsWith("CAPTION_TEXT="))
            {
                caption = ExtractQuotedValue(line["CAPTION_TEXT=".Length..]);
            }
            else if (line.StartsWith("MAIN_TEXT="))
            {
                var rest = line["MAIN_TEXT=".Length..].TrimStart('='); // handle MAIN_TEXT=="..."
                if (!rest.StartsWith('"')) continue;
                rest = rest[1..]; // strip opening "

                if (rest.TrimEnd().EndsWith('"'))
                {
                    // Single-line value
                    mainBuf.Clear().Append(rest.TrimEnd()[..^1]);
                }
                else
                {
                    // Multi-line value
                    inMain = true;
                    mainBuf.Clear().Append(rest);
                }
            }
        }

        CommitSection();
        return result;
    }

    // --- Helpers ----------------------------------------------------------

    private static int NumberIn(string line, string name) => Regex.Match(line, $@"\b{name}=(\d+)") is { Success: true } match ? int.Parse(match.Groups[1].Value) : 0;

    private static string[] ReadLinesLatin1(string path) =>
        GameFolder.ReadText(path).ReplaceLineEndings("\n").Split('\n');

    private static string ExtractQuotedValue(string s)
    {
        s = s.TrimStart('=');
        if (!s.StartsWith('"')) return string.Empty;
        s = s[1..];
        if (s.EndsWith('"')) s = s[..^1];
        return s;
    }

    private static string CleanText(string text)
    {
        return text
            .Replace("@P", "\n")
            .TrimStart('\n')
            .Trim();
    }
}
