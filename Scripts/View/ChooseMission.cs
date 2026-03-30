using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class ChooseMission : Control
{
    // Placeholder until the exact index is found via PharaohViewer (GROUP_MAP_SELECTION_HISTORY = PACK_UNLOADED, 33)
    private const int BackgroundIndex  = 247;
    private const int MissionImageIndex = 247;
    private const int VisibleCount      = 12;

    private enum Mode { Campaigns, Individual }

    private Mode   _mode          = Mode.Campaigns;
    private int    _scrollOffset  = 0;
    private int    _selectedMissionId = -1;

    private Button       _individualTab;
    private Button       _campaignsTab;
    private VBoxContainer _contentArea;
    private Control      _scrollButtons;

    private StyleBoxTexture _styleNormal;
    private StyleBoxTexture _stylePressed;
    private StyleBoxTexture _styleHover;

    public override void _Ready()
    {
        var background = GetNodeOrNull<TextureRect>("%Background");
        var bgTexture  = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
        if (bgTexture != null && background != null)
        {
            background.Texture       = bgTexture;
            background.ExpandMode    = TextureRect.ExpandModeEnum.IgnoreSize;
            background.StretchMode   = TextureRect.StretchModeEnum.KeepAspectCovered;
            background.TextureFilter = TextureFilterEnum.Linear;
        }

        var missionImg = GetNodeOrNull<TextureRect>("%MissionImage");
        var missionTex = SGImageLoader.LoadImage(PharaohFiles.Unloaded, MissionImageIndex);
        if (missionTex != null && missionImg != null)
            missionImg.Texture = missionTex;

        var titleLabel = GetNodeOrNull<Label>("%Title");
        if (titleLabel != null)
        {
            var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
            if (font != null) titleLabel.AddThemeFontOverride("font", font);
        }

        (_styleNormal, _stylePressed, _styleHover) = DialogButtonStyleBuilder.Build();

        _individualTab  = GetNode<Button>("%IndividualMissions");
        _campaignsTab   = GetNode<Button>("%Campaigns");
        _contentArea    = GetNode<VBoxContainer>("%ContentArea");
        _scrollButtons  = GetNode<Control>("%ScrollButtons");

        ApplyButtonStyle(_individualTab);
        ApplyButtonStyle(_campaignsTab);
        ApplyButtonStyle(GetNode<Button>("%ScrollUp"));
        ApplyButtonStyle(GetNode<Button>("%ScrollDown"));
        ApplyButtonStyle(GetNode<Button>("%Exit"));
        ApplyButtonStyle(GetNode<Button>("%Play"));

        _individualTab.Pressed += () => SetMode(Mode.Individual);
        _campaignsTab.Pressed  += () => SetMode(Mode.Campaigns);

        GetNode<Button>("%ScrollUp").Pressed   += () => OnScroll(-1);
        GetNode<Button>("%ScrollDown").Pressed += () => OnScroll(+1);
        GetNode<Button>("%Exit").Pressed       += () => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
        // Play is wired per-selection in ShowMissionDetails

        SetMode(Mode.Campaigns);
    }

    private void SetMode(Mode mode)
    {
        _mode = mode;
        _scrollButtons.Visible = (mode == Mode.Individual);

        // Active tab uses pressed style; inactive uses normal
        SetTabActive(_campaignsTab,    mode == Mode.Campaigns);
        SetTabActive(_individualTab,   mode == Mode.Individual);

        foreach (var child in _contentArea.GetChildren())
            child.QueueFree();

        if (mode == Mode.Campaigns)
            PopulateCampaigns();
        else
            PopulateIndividualList();
    }

    private void SetTabActive(Button btn, bool active)
    {
        btn.AddThemeStyleboxOverride("normal",  active ? _stylePressed : _styleNormal);
        btn.AddThemeStyleboxOverride("hover",   active ? _stylePressed : _styleHover);
        btn.AddThemeStyleboxOverride("pressed", _stylePressed);
    }

    private void PopulateCampaigns()
    {
        AddCampaignGroup("Pharaoh",    MissionData.Pharaoh);
        AddCampaignGroup("Cleopatra",  MissionData.Cleopatra);
    }

    private void AddCampaignGroup(string groupName, CampaignDef[] campaigns)
    {
        var header = new Label { Text = groupName };
        var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
        if (font != null) header.AddThemeFontOverride("font", font);
        _contentArea.AddChild(header);

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        _contentArea.AddChild(grid);

        foreach (var campaign in campaigns)
        {
            var btn = new Button { Text = campaign.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            ApplyButtonStyle(btn);
            var captured = campaign;
            btn.Pressed += () => ShowCampaignDetails(captured);
            grid.AddChild(btn);
        }
    }

    private void PopulateIndividualList()
    {
        int total = MissionData.Missions.Length;
        _scrollOffset = Mathf.Clamp(_scrollOffset, 0, Mathf.Max(0, total - VisibleCount));

        var normalFont = FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnLight);
        var hoverFont  = FontManager.Instance?.GetFont(FontManager.FontType.NormalYellow);

        for (int i = _scrollOffset; i < Mathf.Min(_scrollOffset + VisibleCount, total); i++)
        {
            var mission = MissionData.Missions[i];
            var label   = new Label { Text = mission.Name, MouseFilter = MouseFilterEnum.Stop };

            if (normalFont != null) label.AddThemeFontOverride("font", normalFont);

            // Highlight on hover
            label.MouseEntered += () =>
            {
                if (hoverFont != null) label.AddThemeFontOverride("font", hoverFont);
            };
            label.MouseExited += () =>
            {
                if (normalFont != null) label.AddThemeFontOverride("font", normalFont);
            };

            var capturedId = mission.Id;
            label.GuiInput += (@event) =>
            {
                if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                    ShowMissionDetails(capturedId);
            };

            _contentArea.AddChild(label);
        }
    }

    private void ShowMissionDetails(int missionId)
    {
        _selectedMissionId = missionId;
        var m = MissionData.Missions[missionId];

        GetNodeOrNull<Label>("%MissionTitle").Text    = m.Name;
        GetNodeOrNull<Label>("%MissionSubtitle").Text = m.Subtitle;
        GetNodeOrNull<Label>("%MissionYear").Text     = m.Year;
        GetNodeOrNull<Label>("%MissionDesc").Text     = m.Description;
        GetNodeOrNull<Control>("%StatsBox").Visible   = false;
    }

    private void ShowCampaignDetails(CampaignDef campaign)
    {
        _selectedMissionId = campaign.MissionIds[0];

        GetNodeOrNull<Label>("%MissionTitle").Text    = campaign.Name;
        GetNodeOrNull<Label>("%MissionSubtitle").Text = string.Empty;
        GetNodeOrNull<Label>("%MissionYear").Text     = string.Empty;
        GetNodeOrNull<Label>("%MissionDesc").Text     = campaign.Description;
        GetNodeOrNull<Control>("%StatsBox").Visible   = false;
    }

    private void OnScroll(int delta)
    {
        int total = MissionData.Missions.Length;
        _scrollOffset = Mathf.Clamp(_scrollOffset + delta, 0, Mathf.Max(0, total - VisibleCount));

        foreach (var child in _contentArea.GetChildren())
            child.QueueFree();

        PopulateIndividualList();
    }

    private void ApplyButtonStyle(Button btn)
    {
        btn.AddThemeStyleboxOverride("normal",  _styleNormal);
        btn.AddThemeStyleboxOverride("pressed", _stylePressed);
        btn.AddThemeStyleboxOverride("hover",   _styleHover);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
    }
}
