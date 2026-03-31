using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class MainMenu : Control
{
	private const int BackgroundIndex = 291;

	private TextureRect _background;
	private Material    _debandingMaterial;

	public override void _Ready()
	{
		_debandingMaterial = ResourceLoader.Load<Material>("res://shaders/debanding_shader.material");
		_background = GetNodeOrNull<TextureRect>("%Background");
		_background.TextureFilter = TextureFilterEnum.Linear;

		GetNode<Button>("%Play").Pressed += OnPlayButtonPressed;
		GetNode<Button>("%Options").Pressed += OnOptionsButtonPressed;
		GetNode<Button>("%Quit").Pressed += () => GetTree().Quit();

		// Apply debanding settings
		UpdateDebanding();
		SettingsManager.Instance.SettingsChanged += UpdateDebanding;

		LoadMenuAssets();
		ApplyButtonStyle();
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
