using System;
using System.Collections.Generic;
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

    /// <summary>See <see cref="Core.Language"/>.</summary>
    public string Language { get; set; } = Core.Language.English;

    /// <summary>The gradients of the backgrounds are smoother.</summary>
    public bool UseDebanding { get; set; } = true;

    /// <summary>The same for the videos, with a shader of their own.</summary>
    public bool DebandsVideos { get; set; }

    /// <summary>The game and its menus look as on an old monitor.</summary>
    public bool UseCrt { get; set; }

    /// <summary>The same for the videos.</summary>
    public bool UseCrtInVideos { get; set; }

    /// <summary>The videos are enlarged with AMD FSR 1.</summary>
    public bool SharpensVideos { get; set; }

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

    /// <summary>Trees do not get in the way of what is built. See <see cref="Pharaoh.Core.Placement.Construction.ClearsTrees"/>.</summary>
    public bool ClearsTrees { get; set; }

    /// <summary>New granaries and storage yards take nothing until told to.</summary>
    public bool StoresStartClosed { get; set; }

    /// <summary>The control panel has what matters of the city under its buttons.</summary>
    public bool ShowsSummary { get; set; }

    /// <summary>The bar at the top also has the ratings, the health of the city and the savings of the family, and leads to the overseers.</summary>
    public bool ShowsCityStatus { get; set; }

    /// <summary>How many cells there are in what is being dragged shows by the mouse.</summary>
    public bool ShowsAreaSize { get; set; }

    /// <summary>The lines between the cells show over the whole map.</summary>
    public bool ShowsGrid { get; set; }

    /// <summary>The same, only around what is being built.</summary>
    public bool ShowsGridAround { get; set; }

    /// <summary>A workplace may be closed without being demolished. See <see cref="CityCommands.CloseAt"/>.</summary>
    public bool ClosesBuildings { get; set; }

    /// <summary>The special orders of a store may be given to others of its kind.</summary>
    public bool CopiesOrders { get; set; }

    /// <summary>The panels of storage yards and granaries have buttons to choose who may use them. See <see cref="CityLife.StoresChooseUsers"/>.</summary>
    public bool StoresChooseUsers { get; set; }

    /// <summary>The menu of overlays also has those of <see cref="OverlayMenu.Others"/>.</summary>
    public bool ShowsMoreOverlays { get; set; }

    /// <summary>The overseers tell how many houses there are of each level, and how far prosperity can go.</summary>
    public bool ShowsMoreReports { get; set; }

    /// <summary>The last few automatic saves are kept, instead of only one.</summary>
    public bool KeepsAutosaves { get; set; }

    /// <summary>What happens is told at the top of the city, and only opens with a click.</summary>
    public bool AlertsOnly { get; set; }

    /// <summary>The messages about a request have a button to send what it asks for, and tell it as soon as there is enough.</summary>
    public bool SendsFromMessages { get; set; }

    /// <summary>See <see cref="Numbers"/>.</summary>
    public bool SeparatesThousands { get; set; }

    /// <summary>What is about to be cleared stays on the map in red, instead of going away before the button is released.</summary>
    public bool MarksCleared { get; set; }

    /// <summary>The building whose panel is open is brighter.</summary>
    public bool LightsSelected { get; set; }

    /// <summary>The mouse at the edge of the window does not scroll the map.</summary>
    public bool StaysAtEdge { get; set; }

    /// <summary>Dragging moves the view with the mouse, instead of the ground.</summary>
    public bool DragsBackwards { get; set; }

    /// <summary>The cities to trade with are in a list beside the map of the kingdom.</summary>
    public bool ListsPartners { get; set; }

    /// <summary>Something goes along the open routes of the map of the kingdom.</summary>
    public bool AnimatesRoutes { get; set; }

    /// <summary>Time slows down when an army arrives. See <see cref="Core.GameSpeed.UnderAttack"/>.</summary>
    public bool SlowsForAttacks { get; set; }

    /// <summary>The soldiers of the company under the mouse, or of the one that waits for orders, are brighter.</summary>
    public bool LightsCompany { get; set; }

    /// <summary>The menu of buildings has the icon of what each one makes.</summary>
    public bool ShowsProducts { get; set; }

    /// <summary>The right button over the city sends away the short banners at its top.</summary>
    public bool DismissesWarnings { get; set; }

    /// <summary>Messages go away after some years, except the lessons.</summary>
    public bool DeletesOldMessages { get; set; }

    /// <summary>The tunes of the city come in any order.</summary>
    public bool ShufflesMusic { get; set; }

    /// <summary>The city is also saved when each year starts, in files of its own.</summary>
    public bool KeepsYears { get; set; }

    /// <summary>The control panel shows the company that the player chooses, instead of a window over the city.</summary>
    public bool ShowsTroops { get; set; }

    /// <summary>The game that rests where the player is about to build goes away.</summary>
    public bool MovesGame { get; set; }

    /// <summary>Only the middle button drags the map.</summary>
    public bool KeepsRightButton { get; set; }

    /// <summary>The keys that the player chose, by what they do. Those with no key are empty, and the others have the usual one.</summary>
    public IReadOnlyDictionary<string, string> Keys { get; set; } = new Dictionary<string, string>();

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

    /// <summary>See <see cref="GameWindow"/>.</summary>
    public WindowState Window { get; set; } = new();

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
        Core.Language.Use(Language);
        Tooltips.Watch(GetTree());
        // The interface does not shrink with the window; this is the size of the original screens.
        GetWindow().MinSize = new Vector2I(640, 480);
        GameIcon.Show();
        AddChild(new GameWindow());
    }

    public void SaveSettings()
    {
        WriteFile();
        EmitSignal(SignalName.SettingsChanged);
    }

    /// <summary>Only keeps them, when nothing that the others care about has changed.</summary>
    public void WriteFile()
    {
        var data = new SettingsData
        {
            Language = Language, UseDebanding = UseDebanding, UseCrt = UseCrt, UseCrtInVideos = UseCrtInVideos, SharpensVideos = SharpensVideos, DebandsVideos = DebandsVideos, CrtColor = CrtColor, Difficulty = Difficulty, Sound = Sound, GameSpeed = GameSpeed, ScrollSpeed = ScrollSpeed,
            ForcedWalkers = ForcedWalkers, GlobalLaborPool = GlobalLaborPool, ShowsReach = ShowsReach, ShowsRounds = ShowsRounds, ClearsTrees = ClearsTrees, StoresStartClosed = StoresStartClosed, ShowsSummary = ShowsSummary, ShowsWarnings = ShowsWarnings,
            OnlyAtTop = OnlyAtTop, UsesClassicalNames = UsesClassicalNames, Autosaves = Autosaves, GodsMayBuild = GodsMayBuild, MouseHelp = MouseHelp,
            ShowsCityStatus = ShowsCityStatus, ShowsAreaSize = ShowsAreaSize, ShowsGrid = ShowsGrid, ShowsGridAround = ShowsGridAround, ClosesBuildings = ClosesBuildings,
            CopiesOrders = CopiesOrders, StoresChooseUsers = StoresChooseUsers, ShowsMoreOverlays = ShowsMoreOverlays, ShowsMoreReports = ShowsMoreReports, KeepsAutosaves = KeepsAutosaves,
            AlertsOnly = AlertsOnly, SendsFromMessages = SendsFromMessages, SeparatesThousands = SeparatesThousands, MarksCleared = MarksCleared, LightsSelected = LightsSelected, StaysAtEdge = StaysAtEdge, DragsBackwards = DragsBackwards, KeepsRightButton = KeepsRightButton,
            ListsPartners = ListsPartners, AnimatesRoutes = AnimatesRoutes,
            MovesGame = MovesGame, ShowsTroops = ShowsTroops, SlowsForAttacks = SlowsForAttacks, LightsCompany = LightsCompany, ShowsProducts = ShowsProducts, DismissesWarnings = DismissesWarnings, DeletesOldMessages = DeletesOldMessages, ShufflesMusic = ShufflesMusic, KeepsYears = KeepsYears,
            Window = Window, Keys = new Dictionary<string, string>(Keys),
        };
        string json = JsonSerializer.Serialize(data);
        using var file = FileAccess.Open(SettingsPath, FileAccess.ModeFlags.Write);
        file.StoreString(json);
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
                Language = data.Language ?? Core.Language.English;
                UseDebanding = data.UseDebanding;
                UseCrt = data.UseCrt;
                UseCrtInVideos = data.UseCrtInVideos ?? data.UseCrt;
                SharpensVideos = data.SharpensVideos;
                DebandsVideos = data.DebandsVideos;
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
                ShowsCityStatus = data.ShowsCityStatus;
                ShowsAreaSize = data.ShowsAreaSize;
                ShowsGrid = data.ShowsGrid;
                ShowsGridAround = data.ShowsGridAround;
                ClosesBuildings = data.ClosesBuildings;
                CopiesOrders = data.CopiesOrders;
                StoresChooseUsers = data.StoresChooseUsers;
                ShowsMoreOverlays = data.ShowsMoreOverlays;
                ShowsMoreReports = data.ShowsMoreReports;
                KeepsAutosaves = data.KeepsAutosaves;
                AlertsOnly = data.AlertsOnly;
                SendsFromMessages = data.SendsFromMessages;
                SeparatesThousands = data.SeparatesThousands;
                MarksCleared = data.MarksCleared;
                LightsSelected = data.LightsSelected;
                StaysAtEdge = data.StaysAtEdge;
                DragsBackwards = data.DragsBackwards;
                KeepsRightButton = data.KeepsRightButton;
                ListsPartners = data.ListsPartners;
                AnimatesRoutes = data.AnimatesRoutes;
                MovesGame = data.MovesGame;
                ShowsTroops = data.ShowsTroops;
                SlowsForAttacks = data.SlowsForAttacks;
                LightsCompany = data.LightsCompany;
                ShowsProducts = data.ShowsProducts;
                DismissesWarnings = data.DismissesWarnings;
                DeletesOldMessages = data.DeletesOldMessages;
                ShufflesMusic = data.ShufflesMusic;
                KeepsYears = data.KeepsYears;
                Window = data.Window ?? new WindowState();
                Keys = data.Keys ?? [];
            }
        }
        catch
        {
            GD.PrintErr("Failed to load settings. Using defaults.");
        }
    }

    private class SettingsData
    {
        public string Language { get; set; } = Core.Language.English;
        public bool UseDebanding { get; set; }
        public bool UseCrt { get; set; }
        public bool? UseCrtInVideos { get; set; } // it used to be the same option
        public bool SharpensVideos { get; set; }
        public bool DebandsVideos { get; set; }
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
        public bool ShowsCityStatus { get; set; }
        public bool ShowsAreaSize { get; set; }
        public bool ShowsGrid { get; set; }
        public bool ShowsGridAround { get; set; }
        public bool ClosesBuildings { get; set; }
        public bool CopiesOrders { get; set; }
        public bool StoresChooseUsers { get; set; }
        public bool ShowsMoreOverlays { get; set; }
        public bool ShowsMoreReports { get; set; }
        public bool KeepsAutosaves { get; set; }
        public bool AlertsOnly { get; set; }
        public bool SendsFromMessages { get; set; }
        public bool SeparatesThousands { get; set; }
        public bool MarksCleared { get; set; }
        public bool LightsSelected { get; set; }
        public bool StaysAtEdge { get; set; }
        public bool DragsBackwards { get; set; }
        public bool KeepsRightButton { get; set; }
        public bool ListsPartners { get; set; }
        public bool AnimatesRoutes { get; set; }
        public bool MovesGame { get; set; }
        public bool ShowsTroops { get; set; }
        public bool SlowsForAttacks { get; set; }
        public bool LightsCompany { get; set; }
        public bool ShowsProducts { get; set; }
        public bool DismissesWarnings { get; set; }
        public bool DeletesOldMessages { get; set; }
        public bool ShufflesMusic { get; set; }
        public bool KeepsYears { get; set; }
        public WindowState Window { get; set; } = new();
        public Dictionary<string, string> Keys { get; set; } = [];
    }
}
