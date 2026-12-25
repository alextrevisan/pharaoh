using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

public partial class ExploreHistory : Control
{
	private const string FirstCampaign = "PREDYNASTIC_PERIOD";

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


	/// <summary>In Begin/Resume Family History, only unlocks the mission after those already won.</summary>
	public static bool MissionsLocked { get; set; }

	private byte[]     _progress;
	private bool       _showObjectives;
	private BaseButton _play;
	private TextList   _missions;
	private string     _campaign = FirstCampaign;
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

		SetMode(individual: false);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");

	private void OnPlay()
	{
		MissionBriefing.MissionId = _selectedMissionId;
		MissionBriefing.Savings   = 0;
		GetTree().ChangeSceneToFile("res://Ui/mission_briefing.tscn");
	}

	private void SetMode(bool individual)
	{
		GetNode<Control>("%CampaignMode").Visible   = !individual;
		GetNode<Control>("%IndividualMode").Visible = individual;
		GetNode<Button>("%Play").Text = individual ? "Play this mission" : "Play";

		if (individual) _missions.Select(Mathf.Max(_missions.Selected, 0));
		else ShowCampaign(_campaign);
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

		_campaign = key;
		Select(campaign.MissionIds[0]);
		GetNode<Label>("%CampaignTitle").Text = campaign.Name;
		GetNode<Label>("%CampaignText").Text  = _play.Disabled ? campaign.SelectionText : campaign.Description;
	}

	private void Select(int missionId)
	{
		_selectedMissionId = missionId;
		// Simplification: ignores the alternative paths in campaign.txt (choice=).
		_play.Disabled = MissionsLocked && missionId > 0
			&& !PlayerDat.IsMissionCompleted(_progress, missionId)
			&& !PlayerDat.IsMissionCompleted(_progress, missionId - 1);
		if (MissionData.GetScenario(missionId) is { } scenario)
			GetNode<TextureRect>("%MissionImage").Texture = ScenarioText.Picture(scenario);
	}
}
