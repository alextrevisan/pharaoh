using System;
using Godot;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pharaoh.Core.Simulation;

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

    /// <summary>Those who serve the streets go all the way around their block instead of wandering, as they do in the original.</summary>
    public bool ForcedWalkers { get; set; }

    /// <summary>Every building with a road gets workers, without recruiters. See <see cref="CityLife.SharesLabor"/>.</summary>
    public bool GlobalLaborPool { get; set; }

    /// <summary>What a building would change around it shows while its place is being chosen.</summary>
    public bool ShowsReach { get; set; }

    /// <summary>And also the roads where those who leave it would pass.</summary>
    public bool ShowsRounds { get; set; }

    /// <summary>Trees do not get in the way of what is built. See <see cref="Pharaoh.Core.GameData.Construction.ClearsTrees"/>.</summary>
    public bool ClearsTrees { get; set; }

    /// <summary>New granaries and storage yards take nothing until told to.</summary>
    public bool StoresStartClosed { get; set; }

    /// <summary>The control panel has what matters of the city under its buttons.</summary>
    public bool ShowsSummary { get; set; }

    /// <summary>The short banners at the top of the city.</summary>
    public bool ShowsWarnings { get; set; } = true;

    /// <summary>The messages that only say so at the top of the city, instead of opening.</summary>
    public PopupKind OnlyAtTop { get; set; }

    /// <summary>The cities have the names the Greeks gave them.</summary>
    public bool UsesClassicalNames { get; set; }

    /// <summary>The city is saved twice a year, always in the same file.</summary>
    public bool Autosaves { get; set; } = true;

    /// <summary>See <see cref="CityLife.GodsMayBuild"/>.</summary>
    public bool GodsMayBuild { get; set; }

    private MouseHelp _mouseHelp = MouseHelp.Full;

    /// <summary>What tells something when the mouse rests over it.</summary>
    public MouseHelp MouseHelp
    {
        get => _mouseHelp;
        set => _mouseHelp = Enum.IsDefined(value) ? value : MouseHelp.Full;
    }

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
        Tooltips.Watch(GetTree());
        // The interface does not shrink with the window; this is the size of the original screens.
        GetWindow().MinSize = new Vector2I(640, 480);
        GameIcon.Show();
    }

    public void SaveSettings()
    {
        var data = new SettingsData
        {
            UseDebanding = UseDebanding, UseCrt = UseCrt, CrtColor = CrtColor, Difficulty = Difficulty, Sound = Sound, GameSpeed = GameSpeed, ScrollSpeed = ScrollSpeed,
            ForcedWalkers = ForcedWalkers, GlobalLaborPool = GlobalLaborPool, ShowsReach = ShowsReach, ShowsRounds = ShowsRounds, ClearsTrees = ClearsTrees, StoresStartClosed = StoresStartClosed, ShowsSummary = ShowsSummary, ShowsWarnings = ShowsWarnings,
            OnlyAtTop = OnlyAtTop, UsesClassicalNames = UsesClassicalNames, Autosaves = Autosaves, GodsMayBuild = GodsMayBuild, MouseHelp = MouseHelp,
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
                ForcedWalkers = data.ForcedWalkers;
                GlobalLaborPool = data.GlobalLaborPool;
                ShowsReach = data.ShowsReach;
                ShowsRounds = data.ShowsRounds;
                ClearsTrees = data.ClearsTrees;
                StoresStartClosed = data.StoresStartClosed;
                ShowsSummary = data.ShowsSummary;
                ShowsWarnings = data.ShowsWarnings;
                OnlyAtTop = data.OnlyAtTop;
                UsesClassicalNames = data.UsesClassicalNames;
                Autosaves = data.Autosaves;
                GodsMayBuild = data.GodsMayBuild;
                MouseHelp = data.MouseHelp;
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
        [JsonPropertyName("ForcedWaterCarriers")] // the only ones at first, and the files have that name
        public bool ForcedWalkers { get; set; }
        public bool GlobalLaborPool { get; set; }
        public bool ShowsReach { get; set; }
        public bool ShowsRounds { get; set; }
        public bool ClearsTrees { get; set; }
        public bool StoresStartClosed { get; set; }
        public bool ShowsSummary { get; set; }
        public bool ShowsWarnings { get; set; } = true;
        public PopupKind OnlyAtTop { get; set; }
        public bool UsesClassicalNames { get; set; }
        public bool Autosaves { get; set; } = true;
        public bool GodsMayBuild { get; set; }
        public MouseHelp MouseHelp { get; set; } = MouseHelp.Full;
    }
}
