using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyHome : Control
{
	public static string FamilyName { get; set; } = string.Empty;

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text = GameText.Own("{0} family", FamilyName);
		UpdateSaveButtons();

		GetNode<Button>("%ResumeFamilyHistory").Pressed    += () => ExploreHistory(locked: true);
		GetNode<Button>("%ChooseAMission").Pressed         += OnChooseAMissionPressed;
		GetNode<Button>("%LoadSavedGame").Pressed          += OnLoadSavedGamePressed;
		GetNode<Button>("%CustomMissions").Pressed         += () => GetTree().ChangeSceneToFile("res://Ui/custom_missions.tscn");
		GetNode<Button>("%ReturnToFamilyRegistry").Pressed += GoBack;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void UpdateSaveButtons()
	{
		bool hasSaves = SaveManager.FamilyHasSaves(FamilyName);
		GetNode<Button>("%ResumeFamilyHistory").Text = hasSaves ? GameText.Own("Resume Family History") : GameText.Own("Begin Family History");
		GetNode<Button>("%LoadSavedGame").Visible    = hasSaves;
	}

	private void OnLoadSavedGamePressed()
	{
		var dialog = GD.Load<PackedScene>("res://Ui/load_game_dialog.tscn").Instantiate<LoadGameDialog>();
		dialog.Closed += UpdateSaveButtons;
		AddChild(dialog);
	}

	private void OnChooseAMissionPressed()
	{
		if (SaveManager.FamilyHasSaves(FamilyName))
			ExploreHistory(locked: false);
		else
			ConfirmDialog.Ask(this, GameText.Own("No Missions Won By Family"),
				GameText.Own("Please 'Begin Family History' if you are new to Pharaoh.  Continue to choose mission?"),
				() => ExploreHistory(locked: false));
	}

	private void ExploreHistory(bool locked)
	{
		View.ExploreHistory.MissionsLocked = locked;
		View.ExploreHistory.Campaign = locked ? View.ExploreHistory.LastReached(FamilyName) : View.ExploreHistory.FirstCampaign;
		GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
}
