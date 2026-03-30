using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class ChooseMission : Control
{
	private const int BackgroundIndex   = 657;
	private const int MissionImageIndex = 247;
	private const int VisibleCount      = 12;

	private enum Mode { Campaigns, Individual }

	private Mode _mode              = Mode.Campaigns;
	private int  _scrollOffset      = 0;
	private int  _selectedMissionId = -1;

	private Button        _individualTab;
	private Button        _campaignsTab;
	private VBoxContainer _contentArea;
	private Control       _scrollButtons;
	private Control       _campaignNodes;

	private StyleBoxTexture _styleNormal;
	private StyleBoxTexture _stylePressed;
	private StyleBoxTexture _styleHover;

	private StyleBoxTexture _campaignNormal;
	private StyleBoxTexture _campaignPressed;
	private StyleBoxTexture _campaignHover;

	public override void _Ready()
	{
		var background = GetNodeOrNull<TextureRect>("%Background");
		var bgTexture  = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
		if (bgTexture != null && background != null)
		{
			background.Texture       = bgTexture;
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

		(_styleNormal, _stylePressed, _styleHover)           = DialogButtonStyleBuilder.Build();
		(_campaignNormal, _campaignPressed, _campaignHover)   = ButtonStyleBuilder.Build();

		_individualTab  = GetNode<Button>("%IndividualMissions");
		_campaignsTab   = GetNode<Button>("%Campaigns");
		_contentArea    = GetNode<VBoxContainer>("%ContentArea");
		_scrollButtons  = GetNode<Control>("%ScrollButtons");
		_campaignNodes  = GetNode<Control>("%CampaignNodes");

		// Tab / scroll / navigation buttons — dialog style
		foreach (var path in new[] { "%IndividualMissions", "%Campaigns", "%ScrollUp", "%ScrollDown", "%Exit", "%Play" })
		{
			if (GetNodeOrNull<Button>(path) is { } btn)
				ApplyButtonStyle(btn);
		}

		// Campaign buttons — main menu style
		foreach (var path in new[]
		{
			"%PredynasticPeriod", "%ArchaicPeriod", "%OldKingdom",
			"%MiddleKingdom", "%NewKingdom",
			"%ValleyOfTheKings", "%AncientConquerors",
			"%RamsesII", "%CleopaptrasCapital"
		})
		{
			if (GetNodeOrNull<Button>(path) is { } btn)
				ApplyCampaignButtonStyle(btn);
		}

		// Apply large font to campaign section headers
		var headerFont = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
		foreach (var path in new[] { "MarginContainer/CampaignNodes/PharaohHeader", "MarginContainer/CampaignNodes/CleopatraHeader" })
		{
			if (GetNodeOrNull<Label>(path) is { } lbl && headerFont != null)
				lbl.AddThemeFontOverride("font", headerFont);
		}

		// Tab switching
		_individualTab.Pressed += () => SetMode(Mode.Individual);
		_campaignsTab.Pressed  += () => SetMode(Mode.Campaigns);

		// Scroll
		GetNode<Button>("%ScrollUp").Pressed   += () => OnScroll(-1);
		GetNode<Button>("%ScrollDown").Pressed += () => OnScroll(+1);

		// Navigation
		GetNode<Button>("%Exit").Pressed += () => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");

		// Campaign buttons → show details
		GetNode<Button>("%PredynasticPeriod").Pressed  += () => ShowCampaignDetails(MissionData.Pharaoh[0]);
		GetNode<Button>("%ArchaicPeriod").Pressed      += () => ShowCampaignDetails(MissionData.Pharaoh[1]);
		GetNode<Button>("%OldKingdom").Pressed         += () => ShowCampaignDetails(MissionData.Pharaoh[2]);
		GetNode<Button>("%MiddleKingdom").Pressed      += () => ShowCampaignDetails(MissionData.Pharaoh[3]);
		GetNode<Button>("%NewKingdom").Pressed         += () => ShowCampaignDetails(MissionData.Pharaoh[4]);
		GetNode<Button>("%ValleyOfTheKings").Pressed   += () => ShowCampaignDetails(MissionData.Cleopatra[0]);
		GetNode<Button>("%AncientConquerors").Pressed  += () => ShowCampaignDetails(MissionData.Cleopatra[1]);
		GetNode<Button>("%RamsesII").Pressed           += () => ShowCampaignDetails(MissionData.Cleopatra[2]);
		GetNode<Button>("%CleopaptrasCapital").Pressed += () => ShowCampaignDetails(MissionData.Cleopatra[3]);

		SetMode(Mode.Campaigns);
	}

	private void SetMode(Mode mode)
	{
		_mode = mode;

		SetTabActive(_campaignsTab,   mode == Mode.Campaigns);
		SetTabActive(_individualTab,  mode == Mode.Individual);

		_campaignNodes.Visible   = mode == Mode.Campaigns;
		_scrollButtons.Visible   = mode == Mode.Individual;
		_contentArea.Visible     = mode == Mode.Individual;

		if (mode == Mode.Individual)
		{
			foreach (var child in _contentArea.GetChildren()) child.QueueFree();
			PopulateIndividualList();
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
		_selectedMissionId = missionId;
		var m = MissionData.Missions[missionId];

		GetNodeOrNull<Label>("%MissionTitle").Text    = m.Name;
		GetNodeOrNull<Label>("%MissionTitle").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnDark));
		GetNodeOrNull<Label>("%MissionSubtitle").Text = m.Subtitle;
		GetNodeOrNull<Label>("%MissionSubtitle").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Label>("%MissionYear").Text     = m.Year;
		GetNodeOrNull<Label>("%MissionYear").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Label>("%MissionDesc").Text     = m.Description;
		GetNodeOrNull<Label>("%MissionDesc").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Control>("%StatsBox").Visible   = false;
	}

	private void ShowCampaignDetails(CampaignDef campaign)
	{
		_selectedMissionId = campaign.MissionIds[0];

		GetNodeOrNull<Label>("%MissionTitle").Text    = campaign.Name;
		GetNodeOrNull<Label>("%MissionTitle").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnDark));
		GetNodeOrNull<Label>("%MissionSubtitle").Text = string.Empty;
		GetNodeOrNull<Label>("%MissionSubtitle").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Label>("%MissionYear").Text     = string.Empty;
		GetNodeOrNull<Label>("%MissionYear").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Label>("%MissionDesc").Text     = campaign.Description;
		GetNodeOrNull<Label>("%MissionDesc").AddThemeFontOverride("font", FontManager.Instance?.GetFont(FontManager.FontType.NormalBlackOnDark));
		GetNodeOrNull<Control>("%StatsBox").Visible   = false;
	}

	private void OnScroll(int delta)
	{
		int total = MissionData.Missions.Length;
		_scrollOffset = Mathf.Clamp(_scrollOffset + delta, 0, Mathf.Max(0, total - VisibleCount));

		foreach (var child in _contentArea.GetChildren()) child.QueueFree();
		PopulateIndividualList();
	}

	private void ApplyButtonStyle(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal",  _styleNormal);
		btn.AddThemeStyleboxOverride("pressed", _stylePressed);
		btn.AddThemeStyleboxOverride("hover",   _styleHover);
	}

	private void ApplyCampaignButtonStyle(Button btn)
	{
		btn.AddThemeStyleboxOverride("normal",  _campaignNormal);
		btn.AddThemeStyleboxOverride("pressed", _campaignPressed);
		btn.AddThemeStyleboxOverride("hover",   _campaignHover);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
