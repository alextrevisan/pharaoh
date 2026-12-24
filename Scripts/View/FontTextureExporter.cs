using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using pharaoh.Scripts.Core;

public partial class FontTextureExporter : Control
{
	[Export] private OptionButton FontSelectDropdown { get; set; }
	[Export] private Label InfoLabel { get; set; }
	[Export] private TextureRect PreviewTextureRect { get; set; }
	[Export] private Button ExportButton { get; set; }
	[Export] private Label StatusLabel { get; set; }
	[Export] private Button CloseButton { get; set; }

	private pharaoh.Scripts.Core.FontManager _fontManager;
	private int _selectedFontIndex = -1;

	private const string EXPORT_PATH = "res://Assets/Fonts";

	// Font ranges as specified
	private readonly FontRange[] _fontRanges = new FontRange[]
	{
		new FontRange { Name = "Font 0 (Base)", StartIdx = 26, EndIdx = 105, CharSet = pharaoh.Scripts.Core.FontManager.CharsBase },
		new FontRange { Name = "Font 1 (Base)", StartIdx = 106, EndIdx = 185, CharSet = pharaoh.Scripts.Core.FontManager.CharsBase },
		new FontRange { Name = "Font 2 (Extended)", StartIdx = 200, EndIdx = 333, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 3 (Extended)", StartIdx = 334, EndIdx = 467, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 4 (Extended)", StartIdx = 468, EndIdx = 601, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 5 (Extended)", StartIdx = 602, EndIdx = 735, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 6 (Extended)", StartIdx = 736, EndIdx = 869, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 7 (Extended)", StartIdx = 870, EndIdx = 1003, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 8 (Extended)", StartIdx = 1004, EndIdx = 1137, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 9 (Extended)", StartIdx = 1138, EndIdx = 1271, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 10 (Extended)", StartIdx = 1272, EndIdx = 1405, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull },
		new FontRange { Name = "Font 11 (Extended)", StartIdx = 1406, EndIdx = 1539, CharSet = pharaoh.Scripts.Core.FontManager.CharsFull }
	};

	public override void _Ready()
	{
		_fontManager = pharaoh.Scripts.Core.FontManager.Instance;

		FontSelectDropdown.ItemSelected += OnFontSelected;
		ExportButton.Pressed += OnExportPressed;
		CloseButton.Pressed += OnClosePressed;

		if (_fontManager == null)
		{
			StatusLabel.Text = "Error: FontManager not initialized";
			GD.PrintErr("FontManager.Instance is null");
			return;
		}

		PopulateFontDropdown();
	}

	private void PopulateFontDropdown()
	{
		FontSelectDropdown.Clear();

		for (int i = 0; i < _fontRanges.Length; i++)
		{
			FontSelectDropdown.AddItem(_fontRanges[i].Name, i);
		}

		if (FontSelectDropdown.ItemCount > 0)
		{
			FontSelectDropdown.Select(0);
			_selectedFontIndex = 0;
			UpdateInfo();
		}
	}

	private void OnFontSelected(long index)
	{
		_selectedFontIndex = (int)index;
		UpdateInfo();
		GeneratePreview();
	}

	private void UpdateInfo()
	{
		if (_selectedFontIndex < 0 || _selectedFontIndex >= _fontRanges.Length)
			return;

		var range = _fontRanges[_selectedFontIndex];
		InfoLabel.Text = $"Range: {range.StartIdx}-{range.EndIdx}, Chars: {range.CharSet.Length}";
	}

	private void GeneratePreview()
	{
		if (_selectedFontIndex < 0 || _selectedFontIndex >= _fontRanges.Length)
			return;

		var range = _fontRanges[_selectedFontIndex];
		var texture = CreateFontTexture(range);

		if (texture != null)
		{
			PreviewTextureRect.Texture = texture;
			GD.Print($"Preview generated for {range.Name}");
		}
	}

	private ImageTexture CreateFontTexture(FontRange range)
	{
		try
		{
			string sgPath = GameFolder.Resolve(PharaohFiles.Fonts);
			string pixelPath = GameFolder.Resolve(PharaohFiles.Fonts.Replace(".sg3", ".555"));

			if (sgPath == null || pixelPath == null)
			{
				GD.PrintErr("Font files not found");
				return null;
			}

			var sg = SGFile.FromPath(sgPath);
			var data555 = new DataBuffer(File.ReadAllBytes(pixelPath));

			// Collect all glyph images
			var glyphImages = new List<GlyphImageData>();
			int totalWidth = 0;
			int maxHeight = 0;

			for (int i = 0; i < range.CharSet.Length; i++)
			{
				int spriteIdx = range.StartIdx + i;
				var imageData = LoadGlyphImage(sg, data555, spriteIdx);

				if (imageData != null)
				{
					glyphImages.Add(imageData);
					totalWidth += imageData.Width + 1; // +1 for padding
					maxHeight = Math.Max(maxHeight, imageData.Height);
				}
			}

			if (glyphImages.Count == 0)
			{
				GD.PrintErr("No glyphs loaded");
				return null;
			}

			// Calculate texture dimensions (may wrap to multiple rows)
			const int maxTextureWidth = 2048;
			int textureWidth = Math.Min(totalWidth, maxTextureWidth);
			int textureHeight;

			if (totalWidth > maxTextureWidth)
			{
				int rows = (totalWidth + maxTextureWidth - 1) / maxTextureWidth;
				textureHeight = maxHeight * rows;
			}
			else
			{
				textureHeight = maxHeight;
			}

			GD.Print($"Creating texture: {textureWidth}x{textureHeight}, glyphs: {glyphImages.Count}");

			// Create the texture
			var textureImage = Image.CreateEmpty(textureWidth, textureHeight, false, Image.Format.Rgba8);

			// Blit all glyphs into the texture
			int x = 0, y = 0;
			int currentRowHeight = 0;

			foreach (var glyph in glyphImages)
			{
				if (x + glyph.Width > textureWidth)
				{
					x = 0;
					y += currentRowHeight + 1;
					currentRowHeight = 0;
				}

				// Blit glyph into texture
				for (int gy = 0; gy < glyph.Height; gy++)
				{
					for (int gx = 0; gx < glyph.Width; gx++)
					{
						var color = glyph.Image.GetPixel(gx, gy);
						textureImage.SetPixel(x + gx, y + gy, color);
					}
				}

				x += glyph.Width + 1;
				currentRowHeight = Math.Max(currentRowHeight, glyph.Height);
			}

			return ImageTexture.CreateFromImage(textureImage);
		}
		catch (Exception e)
		{
			GD.PrintErr($"Error creating texture: {e.Message}");
			return null;
		}
	}

	private class GlyphImageData
	{
		public Image Image;
		public int Width;
		public int Height;
	}

	private GlyphImageData LoadGlyphImage(SGFile sg, DataBuffer data555, int index)
	{
		if (index < 0 || index >= sg.Images.Length) return null;

		var img = sg.Images[index];
		if (img == null || img.Width <= 0 || img.Height <= 0) return null;

		try
		{
			img.LoadImageData(data555);
			var sprite = img.Sprite;
			if (sprite == null) return null;

			byte[] rgbaData = sprite.GetRGBAData();
			var godotImage = Image.CreateFromData(img.Width, img.Height, false, Image.Format.Rgba8, rgbaData);

			return new GlyphImageData
			{
				Image = godotImage,
				Width = img.Width,
				Height = img.Height
			};
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed glyph at index {index}: {e.Message}");
			return null;
		}
	}

	private void OnExportPressed()
	{
		if (_selectedFontIndex < 0 || _selectedFontIndex >= _fontRanges.Length)
		{
			StatusLabel.Text = "Error: No font selected";
			return;
		}

		var range = _fontRanges[_selectedFontIndex];
		var texture = CreateFontTexture(range);

		if (texture == null)
		{
			StatusLabel.Text = "Error: Failed to create texture";
			return;
		}

		ExportTexture(texture, range);
	}

	private void ExportTexture(ImageTexture texture, FontRange range)
	{
		try
		{
			// Ensure export directory exists
			string exportPath = ProjectSettings.GlobalizePath(EXPORT_PATH);
			if (!Directory.Exists(exportPath))
			{
				Directory.CreateDirectory(exportPath);
			}

			// Get image data and save as PNG
			var image = texture.GetImage();
			string fileName = $"font_texture_{_selectedFontIndex}.png";
			string filePath = $"{EXPORT_PATH}/{fileName}";

			image.SavePng(filePath);

			StatusLabel.Text = $"Exported: {fileName}";
			GD.Print($"Texture exported successfully: {filePath}");
			GD.Print($"  Size: {image.GetWidth()}x{image.GetHeight()}");
			GD.Print($"  Range: {range.StartIdx}-{range.EndIdx}");
			GD.Print($"  Characters: {range.CharSet.Length}");
		}
		catch (Exception e)
		{
			StatusLabel.Text = $"Error: {e.Message}";
			GD.PrintErr($"Exception exporting texture: {e.Message}");
		}
	}

	private void OnClosePressed()
	{
		GetTree().ChangeSceneToFile("res://Scenes/pharaoh_viewer.tscn");
	}

	private class FontRange
	{
		public string Name;
		public int StartIdx;
		public int EndIdx;
		public string CharSet;
	}
}
