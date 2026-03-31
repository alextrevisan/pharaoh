using System;

namespace pharaoh.Scripts.Core.Data;

public record CampaignDef(int Id, string Name, string Subtitle, string Description, string SelectionText, int[] MissionIds);
public record MissionDef(int Id, string Name, string Subtitle, string Year, string Description);

/// <summary>
/// Loads mission and campaign data at runtime from the original game text files:
///   res://campaign.txt      — mission names and campaign structure
///   res://Pharaoh_MM.txt    — mission briefing texts (title, subtitle, description)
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
    public static string NeverPlayedText =>
        CampaignParser.ReadTextSection("res://Pharaoh_Text.txt", 305) is { Length: > 0 } lines
            ? lines[0]
            : string.Empty;

    // Start years per mission (IDs 0–52), derived from historical record.
    // These are calendar dates, not game content — no copyright concern.
    private static readonly string[] MissionYears =
    [
        "3500 BC", "3200 BC", "3100 BC",                                                         // Predynastic  0-2
        "3000 BC", "2950 BC", "2900 BC", "2850 BC", "2800 BC",                                  // Archaic      3-7
        "2700 BC", "2650 BC", "2600 BC", "2550 BC", "2500 BC", "2450 BC",                       // Old Kingdom  8-13
        "2400 BC", "2380 BC", "2350 BC", "2300 BC", "2250 BC",                                  //              14-18
        "2200 BC", "2150 BC", "2100 BC", "2050 BC",                                             //              19-22
        "2000 BC", "1980 BC", "1960 BC", "1940 BC", "1920 BC",                                  // Middle       23-27
        "1900 BC", "1880 BC", "1860 BC", "1840 BC",                                             //              28-31
        "1550 BC", "1530 BC", "1510 BC", "1490 BC", "1470 BC", "1450 BC",                       // New Kingdom  32-37
        "1400 BC", "1330 BC", "1290 BC",                                                         // Valley       38-40
        "1275 BC", "1274 BC", "1265 BC", "1255 BC",                                             // Anc.Conq.    41-44
        "1250 BC", "1230 BC", "1210 BC",                                                         // Ramses II    45-47
        "280 BC",  "48 BC",   "47 BC",   "32 BC",   "31 BC",                                    // Cleopatra    48-52
    ];

    private static (MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra) Load()
    {
        var briefings         = CampaignParser.ParseMmFile("res://Pharaoh_MM.txt");
        var (names, sections) = CampaignParser.ParseCampaignFile("res://campaign.txt");
        var campaignTexts     = CampaignParser.ParseCampaignDescriptions("res://Pharaoh_Text.txt");

        var missions = CampaignParser.BuildMissions(names, sections, briefings, MissionYears);

        int nextId    = 0;
        var pharaoh   = CampaignParser.BuildCampaigns(sections, CampaignParser.PharaohSections,   missions, campaignTexts, ref nextId);
        var cleopatra = CampaignParser.BuildCampaigns(sections, CampaignParser.CleopatraSections, missions, campaignTexts, ref nextId);

        return (missions, pharaoh, cleopatra);
    }
}
