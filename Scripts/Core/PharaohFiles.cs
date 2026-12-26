namespace pharaoh.Scripts.Core;

/// <summary>
/// Original Pharaoh files, relative to the install folder (see <see cref="GameFolder"/>).
/// </summary>
public static class PharaohFiles
{
    public const string General  = "Data/Pharaoh_General.sg3";
    public const string Unloaded = "Data/Pharaoh_Unloaded.sg3";
    public const string Fonts    = "Data/Pharaoh_Fonts.sg3";

    public const string Campaigns = "campaign.txt";
    public const string Briefings = "Pharaoh_MM.txt";
    public const string Texts     = "Pharaoh_Text.txt";
    public const string EventPhrases = "eventmsg.txt";
    public const string EventReasons = "auto reason phrases.txt";
    public const string Scenarios = "mission1.pak";

    /// <summary>The original program. Only its mouse pointers are used.</summary>
    public const string Program = "Pharaoh.exe";

    public const string CityMusic = "music.txt";
    public const string MenuMusic = "Audio/Music/Setup.mp3";

    /// <summary>Briefing narration. The missions of the Cleopatra expansion, from 38 on, use another prefix.</summary>
    public static string BriefingVoice(int missionId) =>
        $"Audio/Voice/Mission/{(missionId < 38 ? $"{200 + missionId}" : $"C{missionId}")}_mission.mp3";
}
