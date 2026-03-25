using Godot;
using System;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using System.IO;
using pharaoh.Scripts.Core;

public partial class MainMenu : Control
{
	private const string PharaohUnloadedSg3 = "Pharaoh/Data/Pharaoh_Unloaded.sg3";
	private const string PharaohUnloaded555 = "Pharaoh/Data/Pharaoh_Unloaded.555";
	private string GeneralSgPath = "Pharaoh/Data/Pharaoh_General.sg3";
	private string General555Path = "Pharaoh/Data/Pharaoh_General.555";

	private TextureRect _background;
	private VBoxContainer _buttonContainer;

	// These indices are guesses based on typical Pharaoh asset organization.
	// In a final version, these would come from a config or be identified during research.
	private const int BackgroundIndex = 0; 
	private const int ButtonTextureIndex = 1; // Example index for button background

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
		string sgPath = ProjectSettings.GlobalizePath("res://" + PharaohUnloadedSg3);
		string file555Path = ProjectSettings.GlobalizePath("res://" + PharaohUnloaded555);

		if (!File.Exists(sgPath) || !File.Exists(file555Path))
		{
			GD.PrintErr($"Menu assets not found at: {GeneralSgPath}");
			return;
		}

		var sg = SGFile.FromPath(sgPath);
		var data555 = new DataBuffer(File.ReadAllBytes(file555Path));
		GD.Print($"Menu assets loaded. Total images: {sg.Images.Length}");
		// Load background
		var bgTexture = LoadSgImage(sg, data555, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
		}

		// Add buttons
		string[] buttonTexts = { 
			"Play Pharaoh/Cleopatra", 
			"Activision Website", 
			"Mission Editor", 
			"Greatest Families", 
            "Quit" 
		};

		var buttonBgTexture = LoadSgImage(sg, data555, ButtonTextureIndex);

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

	private ImageTexture LoadSgImage(SGFile sg, DataBuffer data555, int index)
	{
		if (index < 0 || index >= sg.Images.Length) return null;

		var img = sg.Images[index];
		if (img == null || img.Width <= 0 || img.Height <= 0) return null;

		try
		{
			img.LoadImageData(data555);
			var sprite = img.Sprite;
			var rgbaData = sprite.GetRGBAData();
			
			var godotImage = Image.CreateFromData(img.Width, img.Height, false, Image.Format.Rgba8, rgbaData);
			return ImageTexture.CreateFromImage(godotImage);
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed to load image {index}: {e.Message}");
			return null;
		}
	}
}
