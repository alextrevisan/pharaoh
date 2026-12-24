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

    private int _difficulty = Core.Difficulty.Normal;

    /// <summary>Level of <see cref="Core.Difficulty"/>, limited to those that exist.</summary>
    public int Difficulty
    {
        get => _difficulty;
        set => _difficulty = Mathf.Clamp(value, 0, Core.Difficulty.Highest);
    }

    public SoundSettings Sound { get; private set; } = new();

    [Signal]
    public delegate void SettingsChangedEventHandler();

    public override void _Ready()
    {
        Instance = this;
        LoadSettings();
        // The interface does not shrink with the window; this is the size of the original screens.
        GetWindow().MinSize = new Vector2I(640, 480);
    }

    public void SaveSettings()
    {
        var data = new SettingsData { UseDebanding = UseDebanding, Difficulty = Difficulty, Sound = Sound };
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
                Difficulty = data.Difficulty;
                Sound = data.Sound ?? new SoundSettings();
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
        public int Difficulty { get; set; } = Core.Difficulty.Normal;
        public SoundSettings Sound { get; set; } = new();
    }
}
