using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

public partial class MainMenu : Control
{
	private const string PharaohUnloadedSg3 = "Pharaoh/Data/Pharaoh_Unloaded.sg3";
	private const string PharaohUnloaded555 = "Pharaoh/Data/Pharaoh_Unloaded.555";
	
	private const int BackgroundIndex = 291;
	
	private const string PharaohGeneralSg3 = "Pharaoh/Data/Pharaoh_General.sg3"
	private const string PharaohGeneral555 = "Pharaoh/Data/Pharaoh_General.555"
	
	private const int ButtonPressedLeftIndex = 221;
	private const int ButtonPressedMiddleIndex = 222;
	private const int ButtonPressedRightIndex = 223;
	
	private const int ButtonNormalLeftIndex = 224;
	private const int ButtonNormalMiddleIndex = 225;
	private const int ButtonNormalRightIndex = 226;
	
	private TextureRect _background;
	private VBoxContainer _buttonContainer;

	
	private const int ButtonTextureIndex = 1;
	
	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("Background");
		_buttonContainer = GetNodeOrNull<VBoxContainer>("CenterContainer/VBoxContainer");

		if (_background == null || _buttonContainer == null)
		{
			GD.PrintErr("Required nodes not found in MainMenu scene.");
			return;
		}

		LoadMenuAssets();
	}

	private void LoadMenuAssets()
	{
		if (!File.Exists(PharaohUnloadedSg3) || !File.Exists(PharaohUnloaded555))
		{
			GD.PrintErr($"Menu assets not found at: {PharaohUnloadedSg3}");
			return;
		}

		// Load background
		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		}

		// Add buttons
		string[] buttonTexts = {
			"Play Pharaoh/Cleopatra",
			"Activision Website",
			"Mission Editor",
			"Greatest Families",
            "Quit"
		};

		var buttonBgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, ButtonTextureIndex);

		foreach (var text in buttonTexts)
		{
			var btn = CreateStyledButton(text, buttonBgTexture);
			_buttonContainer.AddChild(btn);

			if (text == "Quit")
			{
				btn.Pressed += () => GetTree().Quit();
			}
		}
	}

	private Button CreateStyledButton(string text, Texture2D bgTexture)
	{
		var btn = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(300, 40),
			Flat = true,
		};

		if (bgTexture != null)
		{
			var styleBox = new StyleBoxTexture();
			styleBox.Texture = bgTexture;
			// Set margins for 9-patch if necessary
			styleBox.TextureMarginLeft = 10;
			styleBox.TextureMarginRight = 10;
			styleBox.TextureMarginTop = 5;
			styleBox.TextureMarginBottom = 5;

			btn.AddThemeStyleboxOverride("normal", styleBox);
			btn.AddThemeStyleboxOverride("hover", styleBox); // Add hover effect later
			btn.AddThemeStyleboxOverride("pressed", styleBox);
		}

		// Apply font and color
		//btn.AddThemeColorOverride("font_color", new Color(0.2f, 0.1f, 0, 1)); // Dark brown
		btn.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnDark));
		return btn;
	}
}
