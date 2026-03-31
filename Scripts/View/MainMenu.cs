using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class MainMenu : Control
{
	private const int BackgroundIndex = 291;

	private TextureRect _background;

	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("%Background");
		_background.TextureFilter = TextureFilterEnum.Linear;

		GetNode<Button>("%Play").Pressed += OnPlayButtonPressed;
		GetNode<Button>("%Options").Pressed += OnOptionsButtonPressed;
		GetNode<Button>("%Quit").Pressed += () => GetTree().Quit();

		LoadMenuAssets();
		ApplyButtonStyle();
	}

	private void OnPlayButtonPressed()
	{
		GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
	}

	private void OnOptionsButtonPressed()
	{
		var options = ResourceLoader.Load<PackedScene>("res://Ui/options_dialog.tscn").Instantiate();
		AddChild(options);
	}

	private void LoadMenuAssets()
	{
		var bgTexture = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		}
	}

	private void ApplyButtonStyle()
	{
		var (normal, pressed, hover) = ButtonStyleBuilder.Build();

		foreach (var path in new[] { "%Play", "%Options", "%ActivisionWebsite", "%MissionEditor", "%GreatestFamilies", "%Quit" })
		{
			var btn = GetNodeOrNull<Button>(path);
			if (btn == null) continue;
			btn.AddThemeStyleboxOverride("normal",  normal);
			btn.AddThemeStyleboxOverride("pressed", pressed);
			btn.AddThemeStyleboxOverride("hover",   hover);
		}
	}
}
