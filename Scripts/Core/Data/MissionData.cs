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

    private static (MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra) Load()
    {
        var briefings         = CampaignParser.ParseMmFile("res://Pharaoh_MM.txt");
        var (names, sections) = CampaignParser.ParseCampaignFile("res://campaign.txt");
        var campaignTexts     = CampaignParser.ParseCampaignDescriptions("res://Pharaoh_Text.txt");

        var missions = CampaignParser.BuildMissions(names, sections, briefings);

        int nextId    = 0;
        var pharaoh   = CampaignParser.BuildCampaigns(sections, CampaignParser.PharaohSections,   missions, campaignTexts, ref nextId);
        var cleopatra = CampaignParser.BuildCampaigns(sections, CampaignParser.CleopatraSections, missions, campaignTexts, ref nextId);

        return (missions, pharaoh, cleopatra);
    }
}
