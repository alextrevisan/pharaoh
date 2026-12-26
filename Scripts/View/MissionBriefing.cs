using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>Presents the mission chosen in Explore History before starting it.</summary>
public partial class MissionBriefing : Control
{
	private const int TextSection = 62;

	private const string Indent = "        ";

	// In the original, the narration starts one second earlier, with only the background in view.
	private const double IntroSeconds = 1;

	public static int MissionId { get; set; }
	/// <summary>What the family has from the mission before.</summary>
	public static int Savings { get; set; }

	/// <summary>The city of the mission has loaded.</summary>
	public bool IsReady => GameLauncher.IsReady;

	private SavedCity _city; // only when it is reviewed from there

	/// <summary>Shows the goals again, over the city.</summary>
	public static void Review(Node parent, SavedCity city)
	{
		var briefing = GD.Load<PackedScene>("res://Ui/mission_briefing.tscn").Instantiate<MissionBriefing>();
		briefing._city = city;
		parent.AddChild(briefing);
	}

	public override void _Ready()
	{
		int number   = _city?.File.Mission ?? MissionId;
		var mission  = MissionData.Missions.ElementAtOrDefault(number);
		var scenario = _city?.Scenario ?? MissionData.GetScenario(number);
		GetNode<Label>("%Title").Text       = mission?.Title ?? scenario?.Subtitle ?? string.Empty; // a map of its own has no mission
		GetNode<Label>("%Subtitle").Text    = mission?.Subtitle ?? string.Empty;
		GetNode<Label>("%Description").Text = mission != null ? "\n" + Indent + mission.Description.Replace("\n\n", "\n" + Indent)
			: scenario is { OpenPlay: true } ? "\n" + Indent + GameText.Get(145, 0, string.Empty) : string.Empty;
		GetNode<Label>("%ObjectivesTitle").Text = GameText.Get(TextSection, 10, "Objectives");

		string[] goals = scenario != null ? Goals(scenario) : [];
		var boxes = GetNode("%Goals").GetChildren();
		for (int i = 0; i < boxes.Count; i++)
			ShowBox((Control)boxes[i], goals.ElementAtOrDefault(i));
		ShowBox(GetNode<Control>("%Hint"), Hints.First(number) is { } hint ? GameText.Get(TextSection, hint, string.Empty) : string.Empty);

		if (_city != null)
		{
			GetNode<CanvasItem>("%Difficulty").Hide();
			GetNode<BaseButton>("%Continue").Pressed += QueueFree;
			return;
		}

		SoundManager.Instance.PlaySpeech(PharaohFiles.BriefingVoice(MissionId));
		var screen = GetNode<Control>("Screen");
		screen.Hide();
		var intro = CreateTween();
		intro.TweenProperty(screen, "visible", true, 0).SetDelay(IntroSeconds);

		// The city loads while the player reads.
		var request = new StartMission(MissionId, Savings);
		GetNode<BaseButton>("%Continue").Pressed += () => GameLauncher.Start(this, request);
		GetNode<DifficultySelector>("%Difficulty").Changed += () => GameLauncher.Prepare(request);
		Callable.From(() => GameLauncher.Prepare(request)).CallDeferred();
	}

	public override void _ExitTree()
	{
		if (_city != null) return;
		SoundManager.Instance.StopSpeech();
		GameLauncher.Forget();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
			if (_city == null) GoBack();
			else
			{
				GetViewport().SetInputAsHandled();
				QueueFree();
			}
		}
	}

	private static string[] Goals(Scenario s) => new[]
	{
		Goal(11, "Population of", s.Population),
		// In the original, a box that starts with a number has a space before it.
		s.HousingCount == 0 ? string.Empty : " " + ScenarioText.HousingGoal(s),
		Goal(12, "Culture rating of", s.Culture),
		Goal(13, "Prosperity rating of", s.Prosperity),
		Goal(14, "Monument rating of", s.Monument),
		Goal(15, "Kingdom rating of", s.Kingdom),
	}.Where(goal => goal != string.Empty).ToArray();

	private static string Goal(int text, string fallback, int? value) =>
		value == null ? string.Empty : $"{GameText.Get(TextSection, text, fallback)} {value}";

	private static void ShowBox(Control box, string text)
	{
		box.Visible = !string.IsNullOrEmpty(text);
		box.GetNode<Label>("Text").Text = text ?? string.Empty;
	}

	private void GoBack()
	{
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);
		GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
	}
}
