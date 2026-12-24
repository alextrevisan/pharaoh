using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private static readonly PackedScene ConfirmDialogScene =
		GD.Load<PackedScene>("res://Ui/confirm_dialog.tscn");

	private TextureRect _background;
	private Material    _debandingMaterial;
	private ItemList    _families;
	private Button      _delete;
	private Button      _proceed;

	public override void _Ready()
	{
		_debandingMaterial = ResourceLoader.Load<Material>("res://shaders/debanding_shader.material");
		_background = GetNodeOrNull<TextureRect>("%Background");

		// Apply debanding settings
		UpdateDebanding();
		SettingsManager.Instance.SettingsChanged += UpdateDebanding;

		_families = GetNode<ItemList>("%ItemList");
		_delete   = GetNode<Button>("%DeleteFamily");
		_proceed  = GetNode<Button>("%Proceed");

		ApplyDialogButtonStyle();
		PopulateFamilyList();

		_families.ItemSelected  += _ => UpdateButtons();
		_families.ItemActivated += _ => OnProceedPressed();

		GetNode<Button>("%CreateFamily").Pressed     += () => GetTree().ChangeSceneToFile("res://Ui/enter_family_name.tscn");
		_delete.Pressed                              += OnDeleteFamilyPressed;
		_proceed.Pressed                             += OnProceedPressed;
		GetNode<Button>("%ReturnToMainMenu").Pressed += ReturnToMainMenuPressed;
	}

	public override void _ExitTree()
	{
		SettingsManager.Instance.SettingsChanged -= UpdateDebanding;
	}

	private string SelectedFamily =>
		_families.GetSelectedItems() is { Length: > 0 } selected ? _families.GetItemText(selected[0]) : null;

	private void UpdateDebanding()
	{
		if (_background != null)
		{
			_background.Material = SettingsManager.Instance.UseDebanding ? _debandingMaterial : null;
		}
	}

	private void PopulateFamilyList()
	{
		_families.Clear();
		foreach (var name in SaveManager.Instance.GetFamilies())
			_families.AddItem(name);
		UpdateButtons();
	}

	private void UpdateButtons()
	{
		_delete.Disabled  = SelectedFamily == null;
		_proceed.Disabled = SelectedFamily == null;
	}

	private void OnDeleteFamilyPressed()
	{
		if (SelectedFamily is not { } name) return;

		var dialog = ConfirmDialogScene.Instantiate<ConfirmDialog>();
		dialog.Title   = "Delete Family";
		dialog.Message = $"Delete the {name} family and all of its saved games?";
		dialog.Confirmed += () =>
		{
			SaveManager.Instance.DeleteFamily(name);
			PopulateFamilyList();
		};
		AddChild(dialog);
	}

	private void ApplyDialogButtonStyle()
	{
		var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();

		foreach (var path in new[] { "%CreateFamily", "%DeleteFamily", "%Proceed", "%ReturnToMainMenu" })
		{
			var btn = GetNodeOrNull<Button>(path);
			if (btn == null) continue;
			btn.AddThemeStyleboxOverride("normal",  normal);
			btn.AddThemeStyleboxOverride("pressed", pressed);
			btn.AddThemeStyleboxOverride("hover",   hover);
			btn.AddThemeStyleboxOverride("disabled", normal);
		}
	}

	private void OnProceedPressed()
	{
		if (SelectedFamily is not { } name) return;

		FamilyHome.FamilyName = name;
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}

	private void ReturnToMainMenuPressed()
	{
		GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
	}
}
