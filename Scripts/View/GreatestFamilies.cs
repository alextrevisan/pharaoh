using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>High score table, read from highscore.jas.</summary>
public partial class GreatestFamilies : Control
{
	private const int TextSection           = 296;
	private const int DifficultyTextSection = 153;

	private static readonly string[] Difficulties = ["Very easy", "Easy", "Normal", "Hard", "Very hard"];

	public override void _Ready()
	{
		var title  = GetNode<Label>("%Title");
		title.Text = GameText.Get(TextSection, 0, "Eternal Houses of Egypt");
		title.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnLight));

		var scores = SaveManager.ReadHighScores();
		var empty  = GetNode<Label>("%Empty");
		empty.Text    = GameText.Get(TextSection, 6, "There are no high scores.");
		empty.Visible = scores.Length == 0;

		if (scores.Length > 0)
			AddRow(GameText.Get(TextSection, 1, "Mission"), GameText.Get(TextSection, 2, "Best Family"),
				GameText.Get(TextSection, 3, "Difficulty Level"), GameText.Get(TextSection, 4, "Score"));
		foreach (var score in scores)
			AddRow(MissionName(score.MissionId), score.Family, DifficultyName(score.Difficulty), score.Score.ToString());

		GetNode<Button>("%Exit").Pressed += GoBack;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private static string MissionName(int id) =>
		id >= 0 && id < MissionData.Missions.Length ? MissionData.Missions[id].Name : string.Empty;

	private static string DifficultyName(int level) =>
		level >= 0 && level < Difficulties.Length
			? GameText.Get(DifficultyTextSection, level + 1, Difficulties[level])
			: string.Empty;

	private void AddRow(params string[] cells)
	{
		foreach (string cell in cells)
			GetNode("%Scores").AddChild(new Label { Text = cell, SizeFlagsHorizontal = SizeFlags.ExpandFill });
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
}
