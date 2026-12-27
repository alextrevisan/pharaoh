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

    // The texts of each campaign: its name, the line under it, what it is about and why it cannot be played yet.
    private const int CampaignTexts = 294, TextsOfEach = 4;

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

            int first = Array.IndexOf([.. PharaohSections, .. CleopatraSections], key) * TextsOfEach;
            result.Add(new CampaignDef(nextId++, key, Text(0, key), Text(1), Text(2), Text(3), [.. missionIds]));

            string Text(int line, string fallback = "") => GameText.Get(CampaignTexts, first + line, fallback).Trim();
        }
        return [.. result];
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
            if (section < 0) return;
            string text = Translated(2, mainBuf.ToString());
            result[section] = new MmBriefing(Translated(0, title), Translated(1, caption), CleanText(text), text, kind) { Layout = layout };

            string Translated(int part, string english) => english.Length == 0 ? english : OriginalTexts.Of(Edition.MessagePlace(section, part)) ?? english;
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
