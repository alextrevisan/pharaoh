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

	public override void _Ready()
	{
		var mission = MissionData.Missions[MissionId];
		GetNode<Label>("%Title").Text       = mission.Title;
		GetNode<Label>("%Subtitle").Text    = mission.Subtitle;
		GetNode<Label>("%Description").Text = "\n" + Indent + mission.Description.Replace("\n\n", "\n" + Indent);
		GetNode<Label>("%ObjectivesTitle").Text = GameText.Get(TextSection, 10, "Objectives");

		string[] goals = MissionData.GetScenario(MissionId) is { } scenario ? Goals(scenario) : [];
		var boxes = GetNode("%Goals").GetChildren();
		for (int i = 0; i < boxes.Count; i++)
			ShowBox((Control)boxes[i], goals.ElementAtOrDefault(i));
		ShowBox(GetNode<Control>("%Hint"), Hints.First(MissionId) is { } hint ? GameText.Get(TextSection, hint, string.Empty) : string.Empty);

		GemScrollBar.Cover(GetNode<ScrollContainer>("Screen/DescriptionScroll").GetVScrollBar());

		SoundManager.Instance.PlaySpeech(PharaohFiles.BriefingVoice(MissionId));
		var screen = GetNode<Control>("Screen");
		screen.Hide();
		var intro = CreateTween();
		intro.TweenProperty(screen, "visible", true, 0).SetDelay(IntroSeconds);

		GetNode<BaseButton>("%Continue").Pressed += () => GameLauncher.Start(this, new StartMission(MissionId, Savings));
	}

	public override void _ExitTree() => SoundManager.Instance.StopSpeech();

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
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
