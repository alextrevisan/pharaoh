using System.Collections.Generic;
using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class MainMenu : Control
{
	private const string PharaohUnloadedSg3 = "res://Data/Pharaoh_Unloaded.sg3";
	private const int BackgroundIndex = 291;

	private TextureRect _background;

	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("Background");
		_background.TextureFilter = TextureFilterEnum.Linear;
		
		GetNode<Button>("%Play").Pressed += OnPlayButtonPressed;
		GetNode<Button>("%Quit").Pressed += () =>  GetTree().Quit(); 
		
		LoadMenuAssets();
	}
	
	private void OnPlayButtonPressed()
	{
		GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
	}

	private void LoadMenuAssets()
	{
		// Load background
		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		}

		// Buttons now use global theme from ThemeManager autoload
	}
}
