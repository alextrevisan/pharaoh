using System.Collections.Generic;
using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class MainMenu : Control
{
	private const string PharaohUnloadedSg3 = "res://Pharaoh/Data/Pharaoh_Unloaded.sg3";
	private const string PharaohGeneralSg3 = "res://Pharaoh/Data/Pharaoh_General.sg3";

	private const int BackgroundIndex = 291;

	// Button texture indices from Pharaoh_General.sg3
	private const int ButtonNormalLeftIndex = 221;
	private const int ButtonNormalMiddleIndex = 222;
	private const int ButtonNormalRightIndex = 223;
	
	private const int ButtonPressedLeftIndex = 224;
	private const int ButtonPressedMiddleIndex = 225;
	private const int ButtonPressedRightIndex = 226;

	private TextureRect _background;
	private VBoxContainer _buttonContainer;
	private StyleBoxTexture _buttonNormalStyle;
	private StyleBoxTexture _buttonPressedStyle;
	
	private readonly List<Button> _buttons = [];

	public override void _Ready()
	{
		_buttons.AddRange([
			GetNode<Button>("%Play"),
			GetNode<Button>("%ActivisionWebsite"),
			GetNode<Button>("%MissionEditor"),
			GetNode<Button>("%GreatestFamilies"),
			GetNode<Button>("%Quit")
		]);
		_background = GetNodeOrNull<TextureRect>("Background");
		_background.TextureFilter = TextureFilterEnum.Linear;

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
		
		foreach (var button in _buttons)
		{
			button.AddThemeStyleboxOverride("normal", _buttonNormalStyle);
			button.AddThemeStyleboxOverride("pressed", _buttonPressedStyle);
			button.AddThemeStyleboxOverride("hover", _buttonPressedStyle);
			button.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight));
		}
	}
	
	private void CreateButtonStyles()
	{
		var normalLeft = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalLeftIndex);
		var normalMiddle = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalMiddleIndex);
		var normalRight = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonNormalRightIndex);

		var pressedLeft = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedLeftIndex);
		var pressedMiddle = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedMiddleIndex);
		var pressedRight = SGImageLoader.LoadImage(PharaohGeneralSg3, ButtonPressedRightIndex);

		var leftWidth = normalLeft?.GetWidth() ?? 10;
		var rightWidth = normalRight?.GetWidth() ?? 10;
		var height = normalLeft?.GetHeight() ?? 40;
		var minTotalWidth = leftWidth + (normalMiddle?.GetWidth() ?? 50) + rightWidth;

		var normalTexture = CombineButtonParts(normalLeft, normalMiddle, normalRight, minTotalWidth, height);
		var pressedTexture = CombineButtonParts(pressedLeft, pressedMiddle, pressedRight, minTotalWidth, height);

		_buttonNormalStyle = new StyleBoxTexture
		{
			Texture = normalTexture,
			TextureMarginLeft = leftWidth,
			TextureMarginRight = rightWidth,
			TextureMarginTop = 4,
			TextureMarginBottom = 0,
		};

		_buttonPressedStyle = new StyleBoxTexture
		{
			Texture = pressedTexture,
			TextureMarginLeft = leftWidth,
			TextureMarginRight = rightWidth,
			TextureMarginTop = 4,
			TextureMarginBottom = 0
		};
	}
	
	private ImageTexture CombineButtonParts(ImageTexture left, ImageTexture middle, ImageTexture right, int totalWidth, int height)
	{
		if (left == null || middle == null || right == null)
		{
			GD.PrintErr("Missing button parts, creating fallback texture");
			return CreateFallbackButtonTexture(totalWidth, height);
		}

		var leftWidth = left.GetWidth();
		int rightWidth = right.GetWidth();
		int middleWidth = middle.GetWidth();
		int middleStretchWidth = totalWidth - leftWidth - rightWidth;

		var combinedImage = Image.CreateEmpty(totalWidth, height, false, Image.Format.Rgba8);

		BlitImage(combinedImage, left.GetImage(), 0, 0);

		var middleImage = middle.GetImage();
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < middleStretchWidth; x++)
			{
				int srcX = (x * middleWidth) / middleStretchWidth;
				combinedImage.SetPixel(leftWidth + x, y, middleImage.GetPixel(srcX, y));
			}
		}

		BlitImage(combinedImage, right.GetImage(), totalWidth - rightWidth, 0);

		var imageTexture = ImageTexture.CreateFromImage(combinedImage);
		
		return imageTexture;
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

		// Centralizar texto - Godot 4 Button usa ContentHorizontalAlignment
		//btn.ContentHorizontalAlignment = HorizontalAlignment.Center;

		btn.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight));
		return btn;
	}
}
