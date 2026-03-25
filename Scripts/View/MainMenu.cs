using Godot;
using System;
using System.Collections.Generic;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

public partial class MainMenu : Control
{
	private const string PharaohUnloadedSg3 = "res://Pharaoh/Data/Pharaoh_Unloaded.sg3";
	private const string PharaohGeneralSg3 = "res://Pharaoh/Data/Pharaoh_General.sg3";

	private const int BackgroundIndex = 291;

	// Button texture indices from Pharaoh_General.sg3
	private const int ButtonPressedLeftIndex = 221;
	private const int ButtonPressedMiddleIndex = 222;
	private const int ButtonPressedRightIndex = 223;

	private const int ButtonNormalLeftIndex = 224;
	private const int ButtonNormalMiddleIndex = 225;
	private const int ButtonNormalRightIndex = 226;

	private TextureRect _background;
	private VBoxContainer _buttonContainer;
	private StyleBoxTexture _buttonNormalStyle;
	private StyleBoxTexture _buttonPressedStyle;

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
		// Load background
		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		}

		// Create button style from 3 parts (left, middle, right)
		CreateButtonStyles();

		// Add buttons
		string[] buttonTexts = {
			"Play Pharaoh/Cleopatra",
			"Activision Website",
			"Mission Editor",
			"Greatest Families",
			"Quit"
		};

		foreach (var text in buttonTexts)
		{
			var btn = CreateStyledButton(text);
			_buttonContainer.AddChild(btn);

			if (text == "Quit")
			{
				btn.Pressed += () => GetTree().Quit();
			}
		}
	}

	/// <summary>
	/// Creates StyleBoxTextures for button normal and pressed states
	/// by combining 3 parts (left, middle, right) from Pharaoh_General.sg3
	/// </summary>
	private void CreateButtonStyles()
	{
		// Load normal state parts
		var normalLeft = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalLeftIndex);
		var normalMiddle = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalMiddleIndex);
		var normalRight = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalRightIndex);

		// Load pressed state parts
		var pressedLeft = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedLeftIndex);
		var pressedMiddle = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedMiddleIndex);
		var pressedRight = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedRightIndex);

		// Calculate dimensions
		int leftWidth = normalLeft?.GetWidth() ?? 10;
		int rightWidth = normalRight?.GetWidth() ?? 10;
		int height = normalLeft?.GetHeight() ?? 40;
		int minTotalWidth = leftWidth + (normalMiddle?.GetWidth() ?? 50) + rightWidth;

		// Create combined textures
		var normalTexture = CombineButtonParts(normalLeft, normalMiddle, normalRight, minTotalWidth, height);
		var pressedTexture = CombineButtonParts(pressedLeft, pressedMiddle, pressedRight, minTotalWidth, height);

		// Create StyleBoxTexture for normal state
		_buttonNormalStyle = new StyleBoxTexture
		{
			Texture = normalTexture,
			TextureMarginLeft = leftWidth,
			TextureMarginRight = rightWidth,
			TextureMarginTop = 5,
			TextureMarginBottom = 5
		};

		// Create StyleBoxTexture for pressed state
		_buttonPressedStyle = new StyleBoxTexture
		{
			Texture = pressedTexture,
			TextureMarginLeft = leftWidth,
			TextureMarginRight = rightWidth,
			TextureMarginTop = 5,
			TextureMarginBottom = 5
		};
	}

	/// <summary>
	/// Combines 3 button parts (left, middle, right) into a single texture.
	/// The middle part is stretched horizontally to fill the space between left and right.
	/// </summary>
	private ImageTexture CombineButtonParts(ImageTexture left, ImageTexture middle, ImageTexture right, int totalWidth, int height)
	{
		if (left == null || middle == null || right == null)
		{
			GD.PrintErr("Missing button parts, creating fallback texture");
			return CreateFallbackButtonTexture(totalWidth, height);
		}

		int leftWidth = left.GetWidth();
		int rightWidth = right.GetWidth();
		int middleWidth = middle.GetWidth();
		int middleStretchWidth = totalWidth - leftWidth - rightWidth;

		// Create combined image
		var combinedImage = Image.CreateEmpty(totalWidth, height, false, Image.Format.Rgba8);

		// Blit left part (no stretch)
		BlitImage(combinedImage, left.GetImage(), 0, 0);

		// Stretch middle part horizontally
		var middleImage = middle.GetImage();
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < middleStretchWidth; x++)
			{
				int srcX = (x * middleWidth) / middleStretchWidth;
				combinedImage.SetPixel(leftWidth + x, y, middleImage.GetPixel(srcX, y));
			}
		}

		// Blit right part (no stretch)
		BlitImage(combinedImage, right.GetImage(), totalWidth - rightWidth, 0);

		return ImageTexture.CreateFromImage(combinedImage);
	}

	private void BlitImage(Image target, Image source, int startX, int startY)
	{
		for (int y = 0; y < source.GetHeight(); y++)
		{
			for (int x = 0; x < source.GetWidth(); x++)
			{
				target.SetPixel(startX + x, startY + y, source.GetPixel(x, y));
			}
		}
	}

	private ImageTexture CreateFallbackButtonTexture(int width, int height)
	{
		var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
		image.Fill(new Color(0.5f, 0.3f, 0.1f, 1.0f));
		return ImageTexture.CreateFromImage(image);
	}

	private Button CreateStyledButton(string text)
	{
		var btn = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(300, 40),
			Flat = false,
		};

		if (_buttonNormalStyle != null)
		{
			btn.AddThemeStyleboxOverride("normal", _buttonNormalStyle);
		}

		if (_buttonPressedStyle != null)
		{
			btn.AddThemeStyleboxOverride("pressed", _buttonPressedStyle);
			btn.AddThemeStyleboxOverride("hover", _buttonPressedStyle);
		}

		btn.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnDark));
		return btn;
	}
}
