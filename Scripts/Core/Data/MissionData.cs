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
    private static Lazy<(MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra, CampaignFile paths)> _data = new(Load);

    static MissionData() => Language.Changed += () => _data = new(Load);

    public static MissionDef[]  Missions  => _data.Value.missions;
    public static CampaignDef[] Pharaoh   => _data.Value.pharaoh;
    public static CampaignDef[] Cleopatra => _data.Value.cleopatra;

    /// <summary>What comes after each mission.</summary>
    public static CampaignFile Paths => _data.Value.paths;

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

    /// <summary>The campaign that follows when this one is over, or null after the last one of each game.</summary>
    public static CampaignDef CampaignAfter(string key) =>
        new[] { Pharaoh, Cleopatra }.Select(game => game.SkipWhile(c => c.Key != key).ElementAtOrDefault(1)).FirstOrDefault(c => c != null);

    /// <summary>Mission files that are not in the game folder.</summary>
    public static string[] MissingFiles =>
        new[] { PharaohFiles.Campaigns, PharaohFiles.Briefings, PharaohFiles.Texts, PharaohFiles.Scenarios }
            .Where(f => GameFolder.Resolve(f) == null).ToArray();

    private static (MissionDef[] missions, CampaignDef[] pharaoh, CampaignDef[] cleopatra, CampaignFile paths) Load()
    {
        var briefings         = CampaignParser.ParseMmFile(PharaohFiles.Briefings);
        var paths             = CampaignFile.Parse(GameFolder.ReadText(PharaohFiles.Campaigns));

        var missions = CampaignParser.BuildMissions(paths.Names.Select((name, i) => OriginalTexts.Of(Edition.MissionPlace(i)) ?? name).ToArray(), paths.Sections, briefings);

        int nextId    = 0;
        var pharaoh   = CampaignParser.BuildCampaigns(paths.Sections, CampaignParser.PharaohSections,   missions, ref nextId);
        var cleopatra = CampaignParser.BuildCampaigns(paths.Sections, CampaignParser.CleopatraSections, missions, ref nextId);

        return (missions, pharaoh, cleopatra, paths);
    }
}
