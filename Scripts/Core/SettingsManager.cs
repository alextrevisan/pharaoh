using Godot;
using System.Text.Json;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Manages global game settings and persistence.
/// </summary>
public partial class SettingsManager : Node
{
    public static SettingsManager Instance { get; private set; }

    private const string SettingsPath = "user://settings.json";

    public bool UseDebanding { get; set; } = true;

    /// <summary>The picture looks like that of an old monitor.</summary>
    public bool UseCrt { get; set; }

    /// <summary>How strong the colours of that monitor are, as a percentage of what they would be by themselves.</summary>
    public int CrtColor { get; set; } = UsualCrtColor;
    private const int UsualCrtColor = 120;

    private int _difficulty = Core.Difficulty.Normal;

    /// <summary>Level of <see cref="Core.Difficulty"/>, limited to those that exist.</summary>
    public int Difficulty
    {
        get => _difficulty;
        set => _difficulty = Mathf.Clamp(value, 0, Core.Difficulty.Highest);
    }

    /// <summary>The water carriers go all the way around their block instead of wandering, as they do in the original.</summary>
    public bool ForcedWaterCarriers { get; set; }

    /// <summary>The short banners at the top of the city.</summary>
    public bool ShowsWarnings { get; set; } = true;

    public SoundSettings Sound { get; private set; } = new();

    private int _gameSpeed = Core.GameSpeed.Default;
    private int _scrollSpeed = Core.GameSpeed.Highest;

    /// <summary>Speed of time in the city, as a percentage. See <see cref="Core.GameSpeed"/>.</summary>
    public int GameSpeed
    {
        get => _gameSpeed;
        set => _gameSpeed = Mathf.Clamp(value, Core.GameSpeed.Lowest, Core.GameSpeed.Highest);
    }

    /// <summary>Speed at which the map scrolls, as a percentage.</summary>
    public int ScrollSpeed
    {
        get => _scrollSpeed;
        set => _scrollSpeed = Mathf.Clamp(value, Core.GameSpeed.Lowest, Core.GameSpeed.Highest);
    }

    [Signal]
    public delegate void SettingsChangedEventHandler();

    public override void _Ready()
    {
        Instance = this;
        LoadSettings();
        // The interface does not shrink with the window; this is the size of the original screens.
        GetWindow().MinSize = new Vector2I(640, 480);
        GameIcon.Show();
    }

    public void SaveSettings()
    {
        var data = new SettingsData
        {
            UseDebanding = UseDebanding, UseCrt = UseCrt, CrtColor = CrtColor, Difficulty = Difficulty, Sound = Sound, GameSpeed = GameSpeed, ScrollSpeed = ScrollSpeed,
            ForcedWaterCarriers = ForcedWaterCarriers, ShowsWarnings = ShowsWarnings,
        };
        string json = JsonSerializer.Serialize(data);
        using var file = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Write);
        file.StoreString(json);
        EmitSignal(SignalName.SettingsChanged);
    }

    private void LoadSettings()
    {
        if (!FileAccess.FileExists(SettingsPath)) return;

        using var file = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Read);
        string json = file.GetAsText();
        try
        {
            var data = JsonSerializer.Deserialize<SettingsData>(json);
            if (data != null)
            {
                UseDebanding = data.UseDebanding;
                UseCrt = data.UseCrt;
                CrtColor = data.CrtColor;
                Difficulty = data.Difficulty;
                Sound = data.Sound ?? new SoundSettings();
                GameSpeed = data.GameSpeed;
                ScrollSpeed = data.ScrollSpeed;
                ForcedWaterCarriers = data.ForcedWaterCarriers;
                ShowsWarnings = data.ShowsWarnings;
            }
        }
        catch
        {
            GD.PrintErr("Failed to load settings. Using defaults.");
        }
    }

    private class SettingsData
    {
        public bool UseDebanding { get; set; }
        public bool UseCrt { get; set; }
        public int CrtColor { get; set; } = UsualCrtColor;
        public int Difficulty { get; set; } = Core.Difficulty.Normal;
        public SoundSettings Sound { get; set; } = new();
        public int GameSpeed { get; set; } = Core.GameSpeed.Default;
        public int ScrollSpeed { get; set; } = Core.GameSpeed.Highest;
        public bool ForcedWaterCarriers { get; set; }
        public bool ShowsWarnings { get; set; } = true;
    }
}
