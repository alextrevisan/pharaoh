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

	private const float NameMargin = 12;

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
		{
			var button = GetNode<Button>(path);
			button.Pressed += () => ShowCampaign(key);
			// In some languages the whole name does not fit, and what matters is at its end.
			string name = button.Atr(button.Text);
			if (Language.Current != Language.English && button.GetThemeFont("font").GetStringSize(name).X > button.Size.X - NameMargin) button.Text = name.Split(' ')[^1];
		}
		GetNode<Button>("%IndividualMissions").Pressed += () => SetMode(individual: true);
		GetNode<Button>("%Campaigns").Pressed          += () => SetMode(individual: false);
		GetNode<BaseButton>("%Exit").Pressed           += GoBack;
		_play.Pressed += OnPlay;

		var toggle = GetNode<Button>("%ShowObjectives");
		toggle.Disabled = MissionData.GetScenario(0) == null;
		toggle.Pressed += ToggleObjectives;

		_play.Disabled = true;
		if (MissionData.MissingFiles is { Length: > 0 } missing)
			GetNode<Label>("%CampaignText").Text = GameText.Own("Not found in the Pharaoh folder: {0}", string.Join(", ", missing));

		if (MissionsLocked) ShowFamily();
		SetMode(individual: false);
	}

	/// <summary>The history of a family only has its campaigns. Those that it has not come to are yellow, and only tell why.</summary>
	private void ShowFamily()
	{
		GetNode<Label>("%Title").Text = GameText.Own("{0} family", FamilyHome.FamilyName);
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
			if (LastWon(Campaign) is { } last && ChooseCity.GoOn(this, SectionOf(Campaign), last, savings: 0)) return;
			await VideoScreen.Play(this, Videos.OfCampaign(Campaign));
			if (SectionOf(Campaign) is { Steps: [{ Mission: null } first, ..] } asks
				&& ChooseCity.GoOn(this, asks, first, savings: 0)) return;
		}

		MissionBriefing.MissionId = _selectedMissionId;
		MissionBriefing.Savings   = 0;
		GetTree().ChangeSceneToFile("res://Ui/mission_briefing.tscn");
	}

	private static CampaignSection SectionOf(string campaign) => MissionData.Paths.Sections.FirstOrDefault(section => section.Key == campaign);

	/// <summary>In the history of the family, the mission that the campaign goes on from. Null if it starts from the beginning.</summary>
	private CampaignStep LastWon(string campaign) =>
		MissionsLocked ? SectionOf(campaign)?.LastWon(id => PlayerDat.IsMissionCompleted(_progress, id)) : null;

	private void SetMode(bool individual)
	{
		GetNode<Control>("%CampaignMode").Visible   = !individual;
		GetNode<Control>("%IndividualMode").Visible = individual;
		GetNode<Button>("%Play").Text = individual ? GameText.Own("Play this mission") : MissionsLocked ? GameText.Own("Begin") : GameText.Own("Play");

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
		objectives.ShowScenario(mission.Name, Language.Current == Language.English && scenario != null ? scenario.Subtitle : mission.Subtitle, scenario);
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
		var last = LastWon(key);
		// Where the family has a city to pick, it still sees the one that it comes from.
		var next = last is not { Choices.Length: > 1 } ? last == null ? null : SectionOf(key).After(last) : last;
		Select(next?.Mission ?? campaign.MissionIds[0]);
		if (MissionsLocked) GetNode<Button>("%Play").Text = last == null ? GameText.Own("Begin") : GameText.Own("Continue");
		GetNode<Label>("%CampaignTitle").Text = campaign.Name;
		GetNode<Label>("%CampaignText").Text  = _play.Disabled ? campaign.SelectionText
			: last is { Choices.Length: <= 1 } && next?.Mission is { } mission ? $"{MissionData.Missions[mission].Name}\n\n{campaign.Description}" : campaign.Description;
	}

	/// <summary>The last campaign that the family has come to.</summary>
	public static string LastReached(string family)
	{
		var progress = SaveManager.ReadProgress(family);
		return MissionData.Pharaoh.Concat(MissionData.Cleopatra)
			.LastOrDefault(c => c.MissionIds.Length > 0 && IsReached(progress, c.MissionIds[0]))?.Key ?? FirstCampaign;
	}

	internal static bool IsReached(byte[] progress, int missionId) =>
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
