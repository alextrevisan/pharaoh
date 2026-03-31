using System.Collections.Generic;
using System.Text;
using Godot;

namespace pharaoh.Scripts.Core.Data;

/// <summary>
/// Parses campaign.txt and Pharaoh_MM.txt from the original game files.
/// Both files are expected at res:// (project root).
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

    public record MmBriefing(string Caption, string MainText);
    public record CampaignSection(string Key, List<(int MissionId, int MmId)> Missions);
    public record CampaignTextInfo(string Name, string Subtitle, string Description, string SelectionText);

    // --- Public API -------------------------------------------------------

    public static MissionDef[] BuildMissions(
        string[] names,
        List<CampaignSection> sections,
        Dictionary<int, MmBriefing> briefings,
        string[] years = null)
    {
        // Build missionId → mmId map (first occurrence wins)
        var mmMap = new Dictionary<int, int>();
        foreach (var section in sections)
            foreach (var (mId, mmId) in section.Missions)
                mmMap.TryAdd(mId, mmId);

        var missions = new MissionDef[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            MmBriefing b = mmMap.TryGetValue(i, out var mmId) && briefings.TryGetValue(mmId, out var entry) ? entry : null;
            string year = years != null && i < years.Length ? years[i] : string.Empty;
            missions[i] = new MissionDef(i, names[i], b?.Caption ?? string.Empty, year, b?.MainText ?? string.Empty);
        }
        return missions;
    }

    public static CampaignDef[] BuildCampaigns(
        List<CampaignSection> sections,
        string[] sectionKeys,
        MissionDef[] missions,
        Dictionary<string, CampaignTextInfo> campaignTexts,
        ref int nextId)
    {
        var result = new List<CampaignDef>();
        foreach (var key in sectionKeys)
        {
            var section = sections.Find(s => s.Key == key);
            if (section == null) continue;

            // Deduplicate mission IDs preserving order
            var seen      = new HashSet<int>();
            var missionIds = new List<int>();
            foreach (var (mId, _) in section.Missions)
                if (seen.Add(mId)) missionIds.Add(mId);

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

            result.Add(new CampaignDef(nextId++, displayName, subtitle, desc, selection, [.. missionIds]));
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

    // --- campaign.txt parser ----------------------------------------------

    public static (string[] names, List<CampaignSection> sections) ParseCampaignFile(string path)
    {
        var names    = new List<string>();
        var sections = new List<CampaignSection>();
        var lines    = ReadLinesLatin1(path);

        bool inNames      = false;
        CampaignSection current = null;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();

            if (line.StartsWith(';') || line.Length == 0)
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var sectionName = line[1..^1];
                inNames = (sectionName == "MISSION_NAMES");
                current = null;

                if (!inNames)
                {
                    current = new CampaignSection(sectionName, []);
                    sections.Add(current);
                }
                continue;
            }

            if (inNames)
            {
                names.Add(line);
                continue;
            }

            if (current != null && line.StartsWith("mission="))
            {
                var parts = line["mission=".Length..].Split(',');
                if (parts.Length >= 2
                    && int.TryParse(parts[0].Trim(), out var mId)
                    && int.TryParse(parts[1].Trim(), out var mmId))
                {
                    current.Missions.Add((mId, mmId));
                }
            }
        }

        return ([.. names], sections);
    }

    // --- Pharaoh_MM.txt parser --------------------------------------------

    public static Dictionary<int, MmBriefing> ParseMmFile(string path)
    {
        var result = new Dictionary<int, MmBriefing>();
        var lines = ReadLinesLatin1(path);

        int  section      = -1;
        string caption    = string.Empty;
        var mainBuf       = new StringBuilder();
        bool inMain       = false;

        void CommitSection()
        {
            if (section >= 0)
                result[section] = new MmBriefing(caption, CleanText(mainBuf.ToString()));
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
                caption  = string.Empty;
                mainBuf.Clear();
                continue;
            }

            if (section < 0) continue;

            if (line.StartsWith("CAPTION_TEXT="))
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

    // --- Pharaoh_Text.txt plain-section reader ----------------------------

    /// <summary>
    /// Reads all lines belonging to a numbered section (*N ---) in Pharaoh_Text.txt.
    /// Skips blank lines, stops at the next *N marker.
    /// </summary>
    public static string[] ReadTextSection(string path, int sectionNumber)
    {
        var result = new List<string>();
        var lines  = ReadLinesLatin1(path);

        bool inSection = false;
        foreach (var rawLine in lines)
        {
            var line = rawLine.TrimEnd();

            if (line.Length > 1 && line[0] == '*' && char.IsDigit(line[1]))
            {
                int i = 1;
                while (i < line.Length && char.IsDigit(line[i])) i++;
                int num = int.Parse(line[1..i]);

                if (num == sectionNumber) { inSection = true; continue; }
                if (inSection) break; // hit the next section — done
                continue;
            }

            if (!inSection || string.IsNullOrWhiteSpace(line)) continue;

            result.Add(line);
        }

        return [.. result];
    }

    // --- Helpers ----------------------------------------------------------

    private static string[] ReadLinesLatin1(string path)
    {
        if (!FileAccess.FileExists(path)) return [];
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        byte[] buffer = file.GetBuffer((long)file.GetLength());
        string content = Encoding.GetEncoding("iso-8859-1").GetString(buffer);
        return content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    }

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
