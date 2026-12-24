using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class ExploreHistory : Control
{
	private const int FirstPicture  = 295;
	private const int PictureCount  = 49;
	private const int VisibleCount  = 12;

	private static readonly Dictionary<string, string> CampaignButtons = new()
	{
		["%PredynasticPeriod"]  = "PREDYNASTIC_PERIOD",
		["%ArchaicPeriod"]      = "ARCHAIC_PERIOD",
		["%OldKingdom"]         = "OLD_KINGDOM",
		["%MiddleKingdom"]      = "MIDDLE_KINGDOM",
		["%NewKingdom"]         = "NEW_KINGDOM",
		["%ValleyOfTheKings"]   = "VALLEY_OF_THE_KINGS",
		["%AncientConquerors"]  = "ANCIENT_CONQUERORS",
		["%RamsesII"]           = "RAMSES_II",
		["%CleopaptrasCapital"] = "CLEOPATRAS_ALEXANDRIA",
	};

	/// <summary>In Begin/Resume Family History, only unlocks the mission after those already won.</summary>
	public static bool MissionsLocked { get; set; }

	private enum Mode { Campaigns, Individual }

	private Mode _mode              = Mode.Campaigns;
	private int  _scrollOffset      = 0;
	private int  _selectedMissionId = -1;

	private byte[]        _progress;
	private Button        _play;
	private Button        _individualTab;
	private Button        _campaignsTab;
	private VBoxContainer _contentArea;
	private VScrollBar    _contentScrollBar;
	private Control       _campaignNodes;

	private StyleBoxTexture _styleNormal;
	private StyleBoxTexture _stylePressed;
	private StyleBoxTexture _styleHover;

	private StyleBoxTexture _campaignNormal;
	private StyleBoxTexture _campaignPressed;
	private StyleBoxTexture _campaignHover;

	private Material _debandingMaterial;

	public override void _Ready()
	{
		_debandingMaterial = ResourceLoader.Load<Material>("res://shaders/debanding_shader.material");
		_progress = SaveManager.ReadProgress(FamilyHome.FamilyName);
		_play     = GetNode<Button>("%Play");

		var titleLabel = GetNodeOrNull<Label>("%Title");
		if (titleLabel != null)
		{
			var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
			if (font != null) titleLabel.AddThemeFontOverride("font", font);
		}

		(_styleNormal, _stylePressed, _styleHover)           = DialogButtonStyleBuilder.Build();
		(_campaignNormal, _campaignPressed, _campaignHover)   = ButtonStyleBuilder.Build();

		_individualTab  = GetNode<Button>("%IndividualMissions");
		_campaignsTab   = GetNode<Button>("%Campaigns");
		_contentArea    = GetNode<VBoxContainer>("%ContentArea");
		_contentScrollBar = GetNode<VScrollBar>("%ContentScrollBar");
		_campaignNodes  = GetNode<Control>("%CampaignNodes");

		// Tab / scroll / navigation buttons — dialog style
		foreach (var path in new[] { "%IndividualMissions", "%Campaigns", "%Exit", "%Play" })
		{
			if (GetNodeOrNull<Button>(path) is { } btn)
				ApplyButtonStyle(btn);
		}

		// Campaign buttons — main menu style
		foreach (var (path, key) in CampaignButtons)
		{
			var btn = GetNode<Button>(path);
			ApplyCampaignButtonStyle(btn);
			btn.Pressed += () => ShowCampaignDetails(key);
		}

		// Apply large font to campaign section headers
		var headerFont = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
		foreach (var path in new[] { "MarginContainer/CampaignNodes/GridContainer/PharaohHeader", "MarginContainer/CampaignNodes/GridContainer/CleopatraHeader" })
		{
			if (GetNodeOrNull<Label>(path) is { } lbl && headerFont != null)
				lbl.AddThemeFontOverride("font", headerFont);
		}

		// Tab switching
		_individualTab.Pressed += () => SetMode(Mode.Individual);
		_campaignsTab.Pressed  += () => SetMode(Mode.Campaigns);

		// Scroll
		_contentScrollBar.ValueChanged += (val) => OnScrollBarChange((int)val);

		// Debanding toggle
		UpdateDebanding();
		SettingsManager.Instance.SettingsChanged += UpdateDebanding;

		// Navigation
		GetNode<Button>("%Exit").Pressed += OnExit;
		_play.Pressed += OnPlay;

		_play.Disabled = true;
		ShowMissionImage(0);
		if (MissionData.MissingFiles is { Length: > 0 } missing)
			ShowDetails(string.Empty, string.Empty, string.Empty,
				$"Not found in the Pharaoh folder: {string.Join(", ", missing)}");

		SetMode(Mode.Campaigns);
	}

	public override void _ExitTree()
	{
		SettingsManager.Instance.SettingsChanged -= UpdateDebanding;
	}

	private void OnExit() => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");

	private void OnPlay()
	{
		MissionBriefing.MissionId = _selectedMissionId;
		GetTree().ChangeSceneToFile("res://Ui/mission_briefing.tscn");
	}

	private void UpdateDebanding()
	{
		var rect = GetNodeOrNull<TextureRect>("TextureRect");
		if (rect != null)
		{
			rect.Material = SettingsManager.Instance.UseDebanding ? _debandingMaterial : null;
		}
	}

	private void SetMode(Mode mode)
	{
		_mode = mode;

		SetTabActive(_campaignsTab,   mode == Mode.Campaigns);
		SetTabActive(_individualTab,  mode == Mode.Individual);

		_campaignNodes.Visible      = mode == Mode.Campaigns;
		_contentScrollBar.Visible   = mode == Mode.Individual;
		_contentArea.Visible        = mode == Mode.Individual;

		if (mode == Mode.Individual)
		{
			_scrollOffset = 0;
			UpdateScrollBar();
			RepopulateList();
		}
	}

	private void SetTabActive(Button btn, bool active)
	{
		btn.AddThemeStyleboxOverride("normal",  active ? _stylePressed : _styleNormal);
		btn.AddThemeStyleboxOverride("hover",   active ? _stylePressed : _styleHover);
		btn.AddThemeStyleboxOverride("pressed", _stylePressed);
	}

	private void PopulateIndividualList()
	{
		int total = MissionData.Missions.Length;
		_scrollOffset = Mathf.Clamp(_scrollOffset, 0, Mathf.Max(0, total - VisibleCount));

		var normalFont = FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnLight);
		var hoverFont  = FontManager.Instance?.GetFont(FontManager.FontType.NormalYellow);

		for (int i = 0; i < VisibleCount && (_scrollOffset + i) < total; i++)
		{
			var mission = MissionData.Missions[_scrollOffset + i];
			var label   = new Label { Text = mission.Name, MouseFilter = MouseFilterEnum.Stop };
			if (normalFont != null) label.AddThemeFontOverride("font", normalFont);

			label.MouseEntered += () => { if (hoverFont  != null) label.AddThemeFontOverride("font", hoverFont); };
			label.MouseExited  += () => { if (normalFont != null) label.AddThemeFontOverride("font", normalFont); };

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
		var mission = MissionData.Missions[missionId];
		bool won    = PlayerDat.IsMissionCompleted(_progress, missionId);

		Select(missionId);
		string description = won ? mission.Description
			: _play.Disabled ? GameText.Get(294, 40, "You can only replay missions after you complete them successfully.")
			: MissionData.NeverPlayedText;
		ShowDetails(mission.Name, mission.Subtitle, won ? mission.Year : string.Empty, description);
	}

	private void ShowCampaignDetails(string key)
	{
		// Without campaign.txt there are no campaigns; the notice is already on screen.
		if (MissionData.FindCampaign(key) is not { MissionIds.Length: > 0 } campaign) return;

		Select(campaign.MissionIds[0]);
		ShowDetails(campaign.Name, string.Empty, string.Empty,
			_play.Disabled ? campaign.SelectionText : campaign.Description);
	}

	private void Select(int missionId)
	{
		_selectedMissionId = missionId;
		// Simplification: ignores the alternative paths in campaign.txt (choice=).
		_play.Disabled = MissionsLocked && missionId > 0
			&& !PlayerDat.IsMissionCompleted(_progress, missionId)
			&& !PlayerDat.IsMissionCompleted(_progress, missionId - 1);
		ShowMissionImage(missionId);
	}

	// Which picture the original uses in each mission is unknown; here they repeat in order.
	private void ShowMissionImage(int missionId) =>
		GetNode<TextureRect>("%MissionImage").Texture =
			SGImageLoader.LoadImage(PharaohFiles.Unloaded, FirstPicture + missionId % PictureCount);

	private void ShowDetails(string title, string subtitle, string year, string description)
	{
		SetText("%MissionTitle",    title,       FontManager.FontType.LargeBlackOnDark);
		SetText("%MissionSubtitle", subtitle,    FontManager.FontType.NormalWhiteOnDark);
		SetText("%MissionYear",     year,        FontManager.FontType.NormalBlackOnDark);
		SetText("%MissionDesc",     description, FontManager.FontType.NormalBlackOnDark);
		GetNode<Control>("%StatsBox").Visible = false;
	}

	private void SetText(string path, string text, FontManager.FontType font)
	{
		var label = GetNode<Label>(path);
		label.Text = text;
		label.AddThemeFontOverride("font", FontManager.Instance.GetFont(font));
	}

	private void UpdateScrollBar()
	{
		int total = MissionData.Missions.Length;
		int maxOffset = Mathf.Max(0, total - VisibleCount);
		
		_contentScrollBar.MinValue = 0;
		_contentScrollBar.MaxValue = maxOffset;
		_contentScrollBar.Page     = 0; // This forces the grabber to use grabber_min_length (26px)
		_contentScrollBar.Value    = _scrollOffset;
		_contentScrollBar.Step     = 1;
	}

	private void OnScrollBarChange(int value)
	{
		if (_scrollOffset == value) return;
		_scrollOffset = value;
		RepopulateList();
	}

	private void RepopulateList()
	{
		foreach (var child in _contentArea.GetChildren()) child.QueueFree();
		PopulateIndividualList();
	}

	private void OnScroll(int delta)
	{
		int total = MissionData.Missions.Length;
		_scrollOffset = Mathf.Clamp(_scrollOffset + delta, 0, Mathf.Max(0, total - VisibleCount));
		_contentScrollBar.Value = _scrollOffset;
	}

	private void ApplyButtonStyle(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal",  _styleNormal);
		btn.AddThemeStyleboxOverride("pressed", _stylePressed);
		btn.AddThemeStyleboxOverride("hover",   _styleHover);
		btn.AddThemeStyleboxOverride("disabled", _styleNormal);
	}

	private void ApplyCampaignButtonStyle(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal",  _campaignNormal);
		btn.AddThemeStyleboxOverride("pressed", _campaignPressed);
		btn.AddThemeStyleboxOverride("hover",   _campaignHover);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { Pressed: true } mouseBtn)
		{
			if (mouseBtn.ButtonIndex == MouseButton.Right)
				GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
			else if (_mode == Mode.Individual && mouseBtn.ButtonIndex == MouseButton.WheelUp)
				OnScroll(-1);
			else if (_mode == Mode.Individual && mouseBtn.ButtonIndex == MouseButton.WheelDown)
				OnScroll(1);
		}
	}
}
