using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private TextList _families;
	private Button   _delete;
	private Button   _proceed;

	public override void _Ready()
	{
		_families = GetNode<TextList>("%FamilyList");
		_delete   = GetNode<Button>("%DeleteFamily");
		_proceed  = GetNode<Button>("%Proceed");

		_families.ItemSelected  += _ => UpdateButtons();
		_families.ItemActivated += _ => OnProceedPressed();
		_delete.Pressed         += OnDeleteFamilyPressed;
		_proceed.Pressed        += OnProceedPressed;
		GetNode<Button>("%CreateFamily").Pressed     += () => GetTree().ChangeSceneToFile("res://Ui/enter_family_name.tscn");
		GetNode<Button>("%ReturnToMainMenu").Pressed += () => GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");

		PopulateFamilyList();
	}

	private string SelectedFamily => _families.Selected < 0 ? null : _families.Items[_families.Selected];

	private void PopulateFamilyList()
	{
		_families.Items = SaveManager.Instance.GetFamilies();
		_families.Select(0);
		UpdateButtons();
	}

	private void UpdateButtons() =>
		(_proceed.Disabled, _delete.Disabled) = (SelectedFamily == null, SelectedFamily == null || !SaveManager.MayDelete(SelectedFamily));

	private void OnDeleteFamilyPressed()
	{
		if (SelectedFamily is not { } name) return;

		ConfirmDialog.AskDelete(this,
			GameText.Get(5, 90, "Delete Dynasty?"),
			GameText.Get(5, 91, "This deletes the selected dynasty and all of its saved games. Do you really want to do that?"),
			() =>
			{
				SaveManager.Instance.DeleteFamily(name);
				PopulateFamilyList();
			});
	}

	private void OnProceedPressed()
	{
		if (SelectedFamily is not { } name) return;

		FamilyHome.FamilyName = name;
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
