using Godot;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private const string PharaohUnloadedSg3 = "res://Data/Pharaoh_Unloaded.sg3";
	private const int BackgroundIndex = 653;

	private TextureRect _background;

	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("%Background");

		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
			_background.TextureFilter = TextureFilterEnum.Linear;
		}

		ApplyDialogButtonStyle();

		GetNode<Button>("%CreateFamily").Pressed      += () => GetTree().ChangeSceneToFile("res://Ui/enter_family_name.tscn");
		GetNode<Button>("%ReturnToMainMenu").Pressed  += ReturnToMainMenuPressed;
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

	private void ReturnToMainMenuPressed()
	{
		GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
	}
}
