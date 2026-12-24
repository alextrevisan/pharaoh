using System;
using System.Linq;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core.Data;

public record CampaignDef(int Id, string Key, string Name, string Subtitle, string Description, string SelectionText, int[] MissionIds);
public record MissionDef(int Id, string Name, string Title, string Subtitle, string Description);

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

    private static readonly Lazy<Scenario[]> Scenarios =
        new(() => ScenarioFile.LoadCampaign(GameFolder.Resolve(PharaohFiles.Scenarios) ?? string.Empty));

    /// <summary>Date, terrain and goals of the mission, or null if the file is missing.</summary>
    public static Scenario GetScenario(int missionId) => Scenarios.Value.ElementAtOrDefault(missionId);

    /// <summary>Campaign by its campaign.txt key (e.g. "RAMSES_II"), or null if absent.</summary>
    public static CampaignDef FindCampaign(string key) =>
        Pharaoh.Concat(Cleopatra).FirstOrDefault(c => c.Key == key);

    /// <summary>Mission files that are not in the game folder.</summary>
    public static string[] MissingFiles =>
        new[] { PharaohFiles.Campaigns, PharaohFiles.Briefings, PharaohFiles.Texts, PharaohFiles.Scenarios }
            .Where(f => GameFolder.Resolve(f) == null).ToArray();

    private static (MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra) Load()
    {
        var briefings         = CampaignParser.ParseMmFile(PharaohFiles.Briefings);
        var (names, sections) = CampaignParser.ParseCampaignFile(PharaohFiles.Campaigns);
        var campaignTexts     = CampaignParser.ParseCampaignDescriptions(PharaohFiles.Texts);

        var missions = CampaignParser.BuildMissions(names, sections, briefings);

        int nextId    = 0;
        var pharaoh   = CampaignParser.BuildCampaigns(sections, CampaignParser.PharaohSections,   missions, campaignTexts, ref nextId);
        var cleopatra = CampaignParser.BuildCampaigns(sections, CampaignParser.CleopatraSections, missions, campaignTexts, ref nextId);

        return (missions, pharaoh, cleopatra);
    }
}
