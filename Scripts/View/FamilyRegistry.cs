 	using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private const int BackgroundIndex = 653;

	private TextureRect _background;

	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("%Background");

		var bgTexture = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
			_background.TextureFilter = TextureFilterEnum.Linear;
		}

		ApplyDialogButtonStyle();

		GetNode<Button>("%CreateFamily").Pressed     += () => GetTree().ChangeSceneToFile("res://Ui/enter_family_name.tscn");
		GetNode<Button>("%Proceed").Pressed          += OnProceedPressed;
		GetNode<Button>("%ReturnToMainMenu").Pressed += ReturnToMainMenuPressed;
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
		}
	}

	private void OnProceedPressed()
	{
		var list = GetNodeOrNull<ItemList>("%ItemList");
		var selected = list?.GetSelectedItems();
		GD.Print(selected[0]);
		if (selected != null && selected.Length > 0)
			FamilyHome.FamilyName = list.GetItemText(selected[0]);

		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}

	private void ReturnToMainMenuPressed()
	{
		GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
	}
}
