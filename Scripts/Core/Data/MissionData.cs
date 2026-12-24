using System;
using System.Linq;

namespace pharaoh.Scripts.Core.Data;

public record CampaignDef(int Id, string Key, string Name, string Subtitle, string Description, string SelectionText, int[] MissionIds);
public record MissionDef(int Id, string Name, string Title, string Subtitle, string Year, string Description);

/// <summary>
/// Loads mission and campaign data at runtime from the text files in the game folder:
///   campaign.txt      — mission names and campaign structure
///   Pharaoh_MM.txt    — mission briefing texts (title, subtitle, description)
/// No game content is stored in source code.
/// </summary>
public static class MissionData
{
    private static readonly Lazy<(MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra)> _data =
        new(Load);

    public static MissionDef[]  Missions  => _data.Value.missions;
    public static CampaignDef[] Pharaoh   => _data.Value.pharaoh;
    public static CampaignDef[] Cleopatra => _data.Value.cleopatra;

    // Text shown in the right panel when a mission has never been played.
    // Source: Pharaoh_Text.txt section *305, line 0.
    public static string NeverPlayedText => GameText.Get(305, 0, "Your family has never faced this challenge.");

    /// <summary>Campaign by its campaign.txt key (e.g. "RAMSES_II"), or null if absent.</summary>
    public static CampaignDef FindCampaign(string key) =>
        Pharaoh.Concat(Cleopatra).FirstOrDefault(c => c.Key == key);

    /// <summary>Original texts that are not in the game folder.</summary>
    public static string[] MissingFiles =>
        new[] { PharaohFiles.Campaigns, PharaohFiles.Briefings, PharaohFiles.Texts }
            .Where(f => GameFolder.Resolve(f) == null).ToArray();

    // Years the original game shows in Explore History, in mission order.
    private static readonly string[] MissionYears =
    [
        "3500 BC", "3100 BC", "3050 BC", "3000 BC", "2900 BC", "2850 BC", "2685 BC", "2685 BC", // 0-7
        "2650 BC", "2650 BC", "2630 BC", "2600 BC", "2600 BC", "2575 BC", "2575 BC", "2563 BC", // 8-15
        "2551 BC", "2551 BC", "2508 BC", "2465 BC", "2465 BC", "2246 BC", "2246 BC", "2016 BC", // 16-23
        "2015 BC", "1952 BC", "1951 BC", "1880 BC", "1800 BC", "1800 BC", "1710 BC", "1710 BC", // 24-31
        "1541 BC", "1541 BC", "1480 BC", "1479 BC", "1279 BC", "1382 BC", "1490 BC", "1325 BC", // 32-39
        "1290 BC", "1300 BC", "1277 BC", "1270 BC", "1250 BC", "1235 BC", "677 BC",  "395 BC",  // 40-47
        "331 BC",  "305 BC",  "50 BC",   "40 BC",   "35 BC",                                  // 48-52
    ];

    private static (MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra) Load()
    {
        var briefings         = CampaignParser.ParseMmFile(PharaohFiles.Briefings);
        var (names, sections) = CampaignParser.ParseCampaignFile(PharaohFiles.Campaigns);
        var campaignTexts     = CampaignParser.ParseCampaignDescriptions(PharaohFiles.Texts);

        var missions = CampaignParser.BuildMissions(names, sections, briefings, MissionYears);

        int nextId    = 0;
        var pharaoh   = CampaignParser.BuildCampaigns(sections, CampaignParser.PharaohSections,   missions, campaignTexts, ref nextId);
        var cleopatra = CampaignParser.BuildCampaigns(sections, CampaignParser.CleopatraSections, missions, campaignTexts, ref nextId);

        return (missions, pharaoh, cleopatra);
    }
}
