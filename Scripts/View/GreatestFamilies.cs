using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>High score table, read from highscore.jas.</summary>
public partial class GreatestFamilies : Control
{
	private const int TextSection = 296;

	public override void _Ready()
	{
		var title  = GetNode<Label>("%Title");
		title.Text = GameText.Get(TextSection, 0, "Eternal Houses of Egypt");

		var scores = SaveManager.ReadHighScores();
		var empty  = GetNode<Label>("%Empty");
		empty.Text    = GameText.Get(TextSection, 6, "There are no high scores.");
		empty.Visible = scores.Length == 0;

		foreach (var score in scores)
			AddRow(MissionName(score.MissionId), score.Family, Difficulty.Name(score.Difficulty), score.Score.ToString());
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private static string MissionName(int id) =>
		id >= 0 && id < MissionData.Missions.Length ? MissionData.Missions[id].Name : string.Empty;

	private void AddRow(params string[] cells)
	{
		foreach (string cell in cells)
			GetNode("%Scores").AddChild(new Label { Text = cell, ThemeTypeVariation = "DarkLabel" });
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
}
