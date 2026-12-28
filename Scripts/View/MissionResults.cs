using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>How the family did in the mission it has just won. The right button goes on to the next mission.</summary>
public partial class MissionResults : Control
{
	private const int Texts = 148, Praise = 147, Levels = 153;
	private const int PraiseWithoutMission = 37;
	private const string LastOfPharaoh = "NEW_KINGDOM";

	/// <summary>Set by the city before opening this screen.</summary>
	public static MissionResult Result { get; set; }

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text = GameText.Get(62, 0, "Victory");
		GetNode<Label>("%Next").Text  = GameText.Get(13, 1, "Right-click to continue");
		if (Result == null) return; // scene opened directly from the editor

		GetNode<Label>("%Praise").Text  = GameText.Get(Praise, Result.Mission < 0 ? PraiseWithoutMission : Result.Mission, string.Empty);
		GetNode<Label>("%Ratings").Text = string.Join("\n",
			Line(0, "Final Culture rating", Result.Culture), Line(1, "Final Prosperity rating", Result.Prosperity), Line(3, "Final Kingdom Rating", Result.Kingdom),
			Line(5, "Final city funds", Result.Funds), Line(4, "Final population", Result.Population));
		GetNode<Label>("%Score").Text = string.Join("\n",
			$"{Line(7, "Mission was completed in", Result.Months)}  {GameText.Get(Texts, 15, "months")}",
			$"{GameText.Get(Texts, 8, "Least-difficult level:")} {GameText.Get(Levels, Result.Difficulty + 1, string.Empty)}",
			Line(9, "Score:", Result.Score));
		GetNode<Label>("%Comment").Text = GameText.Get(Texts, 10, "Congratulations.");
	}

	/// <summary>Whether the family has won any of the missions that end the last campaign before Cleopatra.</summary>
	internal static bool HasFinishedPharaoh(byte[] progress) =>
		MissionData.Paths.Sections.FirstOrDefault(section => section.Key == LastOfPharaoh) is { } campaign
		&& campaign.Steps.Any(step => step is { Mission: { } mission, Choices.Length: 0 } && campaign.After(step) == null && PlayerDat.IsMissionCompleted(progress, mission));

	private static string Line(int text, string fallback, int value) => $"{GameText.Get(Texts, text, fallback)}  {value}";

	public override async void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		if (MissionData.Paths.Find(Result?.Mission ?? 0) is var (campaign, step))
		{
			if (ChooseCity.GoOn(this, campaign, step, Result?.Savings ?? 0)) return;
			if (MissionData.CampaignAfter(campaign.Key) is { } following)
			{
				ExploreHistory.Campaign = following.Key;
				GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
				return;
			}
			if (campaign.Key == LastOfPharaoh) await VideoScreen.Play(this, Videos.Ending);
		}
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
