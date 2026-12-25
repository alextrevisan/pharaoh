using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>What is left after the enemies take the city: to start the mission again or to leave it.</summary>
public partial class DefeatScreen : Control
{
	private const int Texts = 62;

	/// <summary>How to start the lost mission again. Set by the city before opening this screen.</summary>
	public static StartRequest Again { get; set; }

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text   = GameText.Get(Texts, 1, "Defeat!");
		GetNode<Label>("%Message").Text = GameText.Get(Texts, 16, "The city is lost.");

		var (newGame, replay) = (GetNode<Button>("%NewGame"), GetNode<Button>("%Replay"));
		newGame.Text     = GameText.Get(Texts, 6, "New Game");
		replay.Text      = GameText.Get(Texts, 37, "Replay mission");
		replay.Disabled  = Again == null; // scene opened directly from the editor
		newGame.Pressed += () => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
		replay.Pressed  += () => GameLauncher.Start(this, Again);
	}
}
