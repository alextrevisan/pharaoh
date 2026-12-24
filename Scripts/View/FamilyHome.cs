using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.View;

public partial class FamilyHome : Control
{
	private static readonly PackedScene ConfirmDialogScene =
		GD.Load<PackedScene>("res://Ui/confirm_dialog.tscn");

	public static string FamilyName { get; set; } = string.Empty;

	private TextureRect _background;
	private Material    _debandingMaterial;

	public override void _Ready()
	{
		_debandingMaterial = ResourceLoader.Load<Material>("res://shaders/debanding_shader.material");
		_background = GetNodeOrNull<TextureRect>("%Background");
		// Apply debanding settings
		UpdateDebanding();
		SettingsManager.Instance.SettingsChanged += UpdateDebanding;

		var title = GetNodeOrNull<Label>("%Title");
		if (title != null)
		{
			title.Text = $"{FamilyName} family";
			var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
			if (font != null) title.AddThemeFontOverride("font", font);
		}

		UpdateSaveButtons();
		ApplyButtonStyles();

		GetNode<Button>("%LoadSavedGame").Pressed  += OnLoadSavedGamePressed;
		GetNode<Button>("%CustomMissions").Pressed += () =>
			GetTree().ChangeSceneToFile("res://Ui/custom_missions.tscn");

		GetNode<Button>("%ResumeFamilyHistory").Pressed    += OnBeginOrResumeFamilyHistoryPressed;
		GetNode<Button>("%ChooseAMission").Pressed         += OnChooseAMissionPressed;
		GetNode<Button>("%ReturnToFamilyRegistry").Pressed += () =>
			GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
	}

	public override void _ExitTree()
	{
		SettingsManager.Instance.SettingsChanged -= UpdateDebanding;
	}

	private void UpdateDebanding()
	{
		if (_background != null)
		{
			_background.Material = SettingsManager.Instance.UseDebanding ? _debandingMaterial : null;
		}
	}

	private void UpdateSaveButtons()
	{
		bool hasSaves = SaveManager.FamilyHasSaves(FamilyName);
		GetNode<Button>("%ResumeFamilyHistory").Text = hasSaves ? "Resume Family History" : "Begin Family History";
		GetNode<Button>("%LoadSavedGame").Visible    = hasSaves;
	}

	private void OnLoadSavedGamePressed()
	{
		var dialog = GD.Load<PackedScene>("res://Ui/load_game_dialog.tscn").Instantiate<LoadGameDialog>();
		dialog.Closed += UpdateSaveButtons;
		AddChild(dialog);
	}

	private void OnBeginOrResumeFamilyHistoryPressed()
	{
		ExploreHistory.MissionsLocked = true;
		// "Begin Family History" (no saves) goes directly to mission selection
		// "Resume Family History" (has saves) is also sent here for now — both navigate to choose mission
		GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
	}

	private void OnChooseAMissionPressed()
	{
		ExploreHistory.MissionsLocked = false;
		if (SaveManager.FamilyHasSaves(FamilyName))
		{
			GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
			return;
		}

		var dialog = ConfirmDialogScene.Instantiate<ConfirmDialog>();
		dialog.Title   = "No Missions Won By Family";
		dialog.Message = "Please 'Begin Family History' if you are new to Pharaoh. Continue to choose mission?";
		dialog.Connect("Confirmed", Callable.From(() =>
			GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn")));
		AddChild(dialog);
	}

	private void ApplyButtonStyles()
	{
		var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();

		foreach (var path in new[]
		{
			"%ResumeFamilyHistory", "%ChooseAMission", "%LoadSavedGame",
			"%CustomMissions", "%ReturnToFamilyRegistry"
		})
		{
			var btn = GetNodeOrNull<Button>(path);
			if (btn == null) continue;
			btn.AddThemeStyleboxOverride("normal",  normal);
			btn.AddThemeStyleboxOverride("pressed", pressed);
			btn.AddThemeStyleboxOverride("hover",   hover);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
	}
}
