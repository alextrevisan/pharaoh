using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

public partial class ExploreHistory : Control
{
	public const string FirstCampaign = "PREDYNASTIC_PERIOD";

	private static readonly Dictionary<string, string> CampaignButtons = new()
	{
		["%PredynasticPeriod"]  = FirstCampaign,
		["%ArchaicPeriod"]      = "ARCHAIC_PERIOD",
		["%OldKingdom"]         = "OLD_KINGDOM",
		["%MiddleKingdom"]      = "MIDDLE_KINGDOM",
		["%NewKingdom"]         = "NEW_KINGDOM",
		["%ValleyOfTheKings"]   = "VALLEY_OF_THE_KINGS",
		["%AncientConquerors"]  = "ANCIENT_CONQUERORS",
		["%RamsesII"]           = "RAMSES_II",
		["%CleopaptrasCapital"] = "CLEOPATRAS_ALEXANDRIA",
	};


	/// <summary>The campaign on screen.</summary>
	public static string Campaign { get; set; } = FirstCampaign;

	/// <summary>In Begin/Resume Family History, only unlocks the mission after those already won.</summary>
	public static bool MissionsLocked { get; set; }

	private byte[]     _progress;
	private bool       _showObjectives;
	private BaseButton _play;
	private TextList   _missions;
	private int        _selectedMissionId = -1;

	public override void _Ready()
	{
		_progress = SaveManager.ReadProgress(FamilyHome.FamilyName);
		_play     = GetNode<BaseButton>("%Play");
		_missions = GetNode<TextList>("%MissionList");

		_missions.Items = MissionData.Missions.Select(m => m.Name).ToArray();
		_missions.ItemSelected += ShowMission;

		foreach (var (path, key) in CampaignButtons)
			GetNode<Button>(path).Pressed += () => ShowCampaign(key);
		GetNode<Button>("%IndividualMissions").Pressed += () => SetMode(individual: true);
		GetNode<Button>("%Campaigns").Pressed          += () => SetMode(individual: false);
		GetNode<BaseButton>("%Exit").Pressed           += GoBack;
		_play.Pressed += OnPlay;

		var toggle = GetNode<Button>("%ShowObjectives");
		toggle.Disabled = MissionData.GetScenario(0) == null;
		toggle.Pressed += ToggleObjectives;

		_play.Disabled = true;
		if (MissionData.MissingFiles is { Length: > 0 } missing)
			GetNode<Label>("%CampaignText").Text = $"Not found in the Pharaoh folder: {string.Join(", ", missing)}";

		if (MissionsLocked) ShowFamily();
		SetMode(individual: false);
	}

	/// <summary>The history of a family only has its campaigns. Those that it has not come to are yellow, and only tell why.</summary>
	private void ShowFamily()
	{
		GetNode<Label>("%Title").Text = $"{FamilyHome.FamilyName} family";
		foreach (string path in new[] { "%IndividualMissions", "%Campaigns", "%Exit" }) GetNode<Control>(path).Visible = false;
		foreach (var (path, key) in CampaignButtons)
			if (MissionData.FindCampaign(key) is { MissionIds.Length: > 0 } campaign && !IsReached(_progress, campaign.MissionIds[0]))
				GetNode<Button>(path).AddThemeFontOverride("font", GetThemeFont("font", "YellowLabel"));
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");

	private async void OnPlay()
	{
		if (GetNode<Control>("%CampaignMode").Visible)
		{
			await VideoScreen.Play(this, Videos.OfCampaign(Campaign));
			if (MissionData.Paths.Sections.FirstOrDefault(section => section.Key == Campaign) is { Steps: [{ Mission: null } first, ..] } asks
				&& ChooseCity.GoOn(this, asks, first, savings: 0)) return;
		}

		MissionBriefing.MissionId = _selectedMissionId;
		MissionBriefing.Savings   = 0;
		GetTree().ChangeSceneToFile("res://Ui/mission_briefing.tscn");
	}

	private void SetMode(bool individual)
	{
		GetNode<Control>("%CampaignMode").Visible   = !individual;
		GetNode<Control>("%IndividualMode").Visible = individual;
		GetNode<Button>("%Play").Text = individual ? "Play this mission" : MissionsLocked ? "Begin" : "Play";

		if (individual) _missions.Select(Mathf.Max(_missions.Selected, 0));
		else ShowCampaign(Campaign);
	}

	private void ToggleObjectives()
	{
		_showObjectives = !_showObjectives;
		ShowMission(_selectedMissionId);
	}

	private void ShowMission(int missionId)
	{
		var mission  = MissionData.Missions[missionId];
		var scenario = MissionData.GetScenario(missionId);
		Select(missionId);

		var objectives = GetNode<ObjectivesPanel>("%Objectives");
		objectives.ShowScenario(mission.Name, scenario?.Subtitle ?? mission.Subtitle, scenario);
		objectives.ShowDetails(_showObjectives);
		GetNode<Button>("%ShowObjectives").Text = _showObjectives
			? GameText.Get(44, 220, "Show Prior Results")
			: GameText.Get(44, 221, "Show Mission Objectives");
		GetNode<Label>("%MissionDesc").Text = _showObjectives ? string.Empty
			: PlayerDat.IsMissionCompleted(_progress, missionId) ? mission.Description
			: _play.Disabled ? GameText.Get(294, 40, "You can only replay missions after you complete them successfully.")
			: MissionData.NeverPlayedText;
	}

	private void ShowCampaign(string key)
	{
		// Without campaign.txt there are no campaigns; the notice is already on screen.
		if (MissionData.FindCampaign(key) is not { MissionIds.Length: > 0 } campaign) return;

		Campaign = key;
		Select(campaign.MissionIds[0]);
		GetNode<Label>("%CampaignTitle").Text = campaign.Name;
		GetNode<Label>("%CampaignText").Text  = _play.Disabled ? campaign.SelectionText : campaign.Description;
	}

	/// <summary>The last campaign that the family has come to.</summary>
	public static string LastReached(string family)
	{
		var progress = SaveManager.ReadProgress(family);
		return MissionData.Pharaoh.Concat(MissionData.Cleopatra)
			.LastOrDefault(c => c.MissionIds.Length > 0 && IsReached(progress, c.MissionIds[0]))?.Key ?? FirstCampaign;
	}

	private static bool IsReached(byte[] progress, int missionId) =>
		missionId <= 0 || MissionData.Paths.IsReached(missionId, id => PlayerDat.IsMissionCompleted(progress, id));

	private void Select(int missionId)
	{
		_selectedMissionId = missionId;
		_play.Disabled = MissionsLocked && !IsReached(_progress, missionId);
		_play.Visible  = !_play.Disabled;
		if (MissionData.GetScenario(missionId) is { } scenario)
			GetNode<TextureRect>("%MissionImage").Texture = ScenarioText.Picture(scenario);
	}
}
