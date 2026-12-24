using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

namespace pharaoh.Scripts.Core;

public partial class FontManager : Node
{
	public static FontManager Instance { get; private set; }

	public const string CharsBase = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890!\"%*()-+=:;'?\\/,._";
	public const string CharsExtended = "äáàâëéèêïíìîöóòôüúùûçñæßÄÉÜÑÆŒœÁÂÀÊÈÍÎÌÓÔÒÖÚÛÙ¡¿^°ÅØåø";
	public static readonly string CharsFull = CharsBase + CharsExtended;

	public enum FontType
	{
		BaseFont0,           // 0 - unnamed
		BaseFont1,           // 1 - unnamed
		SmallPlain,          // 2
		NormalBlackOnLight,   // 3
		NormalWhiteOnDark,   // 4
		NormalYellow,        // 5 - Yellow font for Pharaoh
		NormalBlue,          // 6 - Blue font for Pharaoh
		LargeBlackOnLight,   // 7
		LargeBlackOnDark,    // 8
		SmallOutlined,       // 9
		NormalBlackOnDark,   // 10
		SmallShaded          // 11
	}

	public FontFile[] Fonts = new FontFile[12];
	public static readonly string[] FontNames =
	[
		"BaseFont0",          // 0 - unnamed
		"BaseFont1",          // 1 - unnamed
		"SmallPlain",         // 2
		"NormalBackOnLight",  // 3
		"NormalWhiteOnDark",  // 4
		"NormalYellow",       // 5
		"NormalBlue",         // 6
		"LargeBlackOnLight",  // 7
		"LargeBlackOnDark",   // 8
		"SmallOutlined",      // 9
		"NormalBlackOnDark",  // 10
		"SmallShaded"         // 11
	];

	public override void _Ready()
	{
		Instance = this;
		LoadFonts();
	}

	/// <summary>Builds the fonts from the game folder. With no folder chosen, does nothing.</summary>
	public void LoadFonts()
	{
		if (GameFolder.Root == null) return;

		string sgPath = GameFolder.Resolve(PharaohFiles.Fonts);
		string pixelPath = GameFolder.Resolve(PharaohFiles.Fonts.Replace(".sg3", ".555"));

		try
		{
			var sg = SGFile.FromPath(sgPath);
			var data555 = new DataBuffer(File.ReadAllBytes(pixelPath));

			// Basic Fonts (80 chars each) - using in-memory creation
			Fonts[0] = CreateFont(sg, data555, 26, CharsBase, 80, 0);
			Fonts[1] = CreateFont(sg, data555, 106, CharsBase, 80, 1);

			// Extended Fonts (134 chars each) - using in-memory creation
			int[] startIndices = { 200, 334, 468, 602, 736, 870, 1004, 1138, 1272, 1406 };
			for (int i = 0; i < startIndices.Length; i++)
			{
				Fonts[i + 2] = CreateFont(sg, data555, startIndices[i], CharsFull, 134, i + 2);
			}

			GD.Print("All Pharaoh fonts loaded successfully in memory.");
		}
		catch (Exception e)
		{
			GD.PrintErr($"Critical error loading fonts: {e.Message}");
		}
	}
	
	private FontFile CreateFont(SGFile sg, DataBuffer data555, int startIdx, string characterSet, int expectedLength, int fontIndex)
	{
		if (characterSet.Length != expectedLength)
		{
			GD.PrintErr($"Invalid charset length: {characterSet.Length}, expected {expectedLength}");
		}

		string fontName = fontIndex < FontNames.Length ? FontNames[fontIndex] : "";
		string faceName = string.IsNullOrEmpty(fontName) ? "pharaoh" : fontName;

		// Collect all glyph images
		var glyphRects = new List<GlyphRect>();
		int totalWidth = 0;
		int maxHeight = 0;

		for (int i = 0; i < characterSet.Length; i++)
		{
			int spriteIdx = startIdx + i;
			char c = characterSet[i];
			var glyphData = LoadGlyphData(sg, data555, spriteIdx, c);
			if (glyphData != null && glyphData.Image != null)
			{
				glyphRects.Add(new GlyphRect
				{
					Char = c,
					Image = glyphData.Image,
					Width = glyphData.Width,
					Height = glyphData.Height
				});
				totalWidth += glyphData.Width;
				maxHeight = Math.Max(maxHeight, glyphData.Height);
			}
		}

		GD.Print($"CreateFont: idx={fontIndex} name={faceName} startIdx={startIdx}, glyphs={glyphRects.Count}, totalWidth={totalWidth}, maxHeight={maxHeight}");

		// Create atlas image - single row like font_config.gd
		int atlasWidth = totalWidth;
		int atlasHeight = maxHeight;

		var atlasImage = Image.CreateEmpty(atlasWidth, atlasHeight, false, Image.Format.Rgba8);

		// Blit all glyphs into atlas in a single row
		int xOffset = 0;
		var charRects = new List<Rect2>();
		foreach (var glyph in glyphRects)
		{
			// Blit glyph into atlas
			for (int y = 0; y < glyph.Height; y++)
			{
				for (int x = 0; x < glyph.Width; x++)
				{
					var color = glyph.Image.GetPixel(x, y);
					atlasImage.SetPixel(xOffset + x, y, color);
				}
			}

			charRects.Add(new Rect2(xOffset, 0, glyph.Width, glyph.Height));
			xOffset += glyph.Width;
		}

		// Save atlas to user:// for the FNT to reference
		string atlasPath = ProjectSettings.GlobalizePath($"user://pharaoh_font_{fontIndex}.png");
		Error saveErr = atlasImage.SavePng(atlasPath);
		if (saveErr != Error.Ok)
		{
			GD.PrintErr($"Failed to save atlas: {saveErr}");
		}

		// Generate FNT content in memory (BMFont format)
		var fntLines = new List<string>();
		fntLines.Add($"info face=\"{faceName}\" size=16 bold=0 italic=0 charset=\"\" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=1,1");
		fntLines.Add($"common lineHeight={maxHeight + 4} base={maxHeight} scaleW={atlasWidth} scaleH={atlasHeight} pages=1 packed=0");
		fntLines.Add($"page id=0 file=\"pharaoh_font_{fontIndex}.png\"");
		fntLines.Add($"chars count={glyphRects.Count}");

		for (int i = 0; i < glyphRects.Count; i++)
		{
			var glyph = glyphRects[i];
			var rect = charRects[i];
			int unicode = (int)glyph.Char;

			fntLines.Add($"char id={unicode} x={(int)rect.Position.X} y={(int)rect.Position.Y} width={(int)rect.Size.X} height={(int)rect.Size.Y} xoffset=0 yoffset=0 xadvance={(int)rect.Size.X} page=0 chnl=15");
		}

		// Add space character
		fntLines.Add($"char id=32 x=0 y=0 width=0 height=0 xoffset=0 yoffset=0 xadvance=4 page=0 chnl=15");

		// Write FNT to user://
		string fntPath = ProjectSettings.GlobalizePath($"user://pharaoh_font_{fontIndex}.fnt");
		var fntContent = string.Join("\n", fntLines);
		File.WriteAllText(fntPath, fntContent);

		// Load the font using Godot's bitmap font loader (use user:// path format for Godot)
		var font = new FontFile();
		Error loadErr = font.LoadBitmapFont($"user://pharaoh_font_{fontIndex}.fnt");

		if (loadErr != Error.Ok)
		{
			GD.PrintErr($"Failed to load bitmap font: {loadErr}");
		}
		else
		{
			GD.Print($"Font '{faceName}' loaded successfully with {glyphRects.Count} glyphs");
		}
		
		GD.Print(OS.GetUserDataDir());

		return font;
	}

	/// <summary>
	/// Create a font entirely in memory without saving to disk.
	/// Uses Godot's FontFile API to set texture and glyph data directly.
	/// </summary>
	private FontFile CreateFontInMemory(SGFile sg, DataBuffer data555, int startIdx, string characterSet, int expectedLength, int fontIndex)
	{
		if (characterSet.Length != expectedLength)
		{
			GD.PrintErr($"Invalid charset length: {characterSet.Length}, expected {expectedLength}");
		}

		string fontName = fontIndex < FontNames.Length ? FontNames[fontIndex] : "";
		string faceName = string.IsNullOrEmpty(fontName) ? "pharaoh" : fontName;

		// Collect all glyph images
		var glyphRects = new List<GlyphRect>();
		int totalWidth = 0;
		int maxHeight = 0;

		for (int i = 0; i < characterSet.Length; i++)
		{
			int spriteIdx = startIdx + i;
			char c = characterSet[i];
			var glyphData = LoadGlyphData(sg, data555, spriteIdx, c);
			if (glyphData != null && glyphData.Image != null)
			{
				glyphRects.Add(new GlyphRect
				{
					Char = c,
					Image = glyphData.Image,
					Width = glyphData.Width,
					Height = glyphData.Height
				});
				totalWidth += glyphData.Width;
				maxHeight = Math.Max(maxHeight, glyphData.Height);
			}
		}

		GD.Print($"CreateFontInMemory: idx={fontIndex} name={faceName} startIdx={startIdx}, glyphs={glyphRects.Count}, totalWidth={totalWidth}, maxHeight={maxHeight}");

		// Create atlas image - single row
		int atlasWidth = totalWidth;
		int atlasHeight = maxHeight;

		var atlasImage = Image.CreateEmpty(atlasWidth, atlasHeight, false, Image.Format.Rgba8);

		// Blit all glyphs into atlas in a single row
		int xOffset = 0;
		var charRects = new List<Rect2>();
		foreach (var glyph in glyphRects)
		{
			// Blit glyph into atlas
			for (int y = 0; y < glyph.Height; y++)
			{
				for (int x = 0; x < glyph.Width; x++)
				{
					var color = glyph.Image.GetPixel(x, y);
					atlasImage.SetPixel(xOffset + x, y, color);
				}
			}

			charRects.Add(new Rect2(xOffset, 0, glyph.Width, glyph.Height));
			xOffset += glyph.Width;
		}

		// Save atlas temporarily to user://
		string atlasPath = ProjectSettings.GlobalizePath($"user://pharaoh_font_{fontIndex}.png");
		Error saveErr = atlasImage.SavePng(atlasPath);
		if (saveErr != Error.Ok)
		{
			GD.PrintErr($"Failed to save atlas: {saveErr}");
		}

		// Generate FNT content
		var fntLines = new List<string>();
		fntLines.Add($"info face=\"{faceName}\" size=16 bold=0 italic=0 charset=\"\" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=1,1");
		fntLines.Add($"common lineHeight={maxHeight + 4} base={maxHeight} scaleW={atlasWidth} scaleH={atlasHeight} pages=1 packed=0");
		fntLines.Add($"page id=0 file=\"pharaoh_font_{fontIndex}.png\"");
		fntLines.Add($"chars count={glyphRects.Count}");

		for (int i = 0; i < glyphRects.Count; i++)
		{
			var glyph = glyphRects[i];
			var rect = charRects[i];
			int unicode = (int)glyph.Char;
			fntLines.Add($"char id={unicode} x={(int)rect.Position.X} y={(int)rect.Position.Y} width={(int)rect.Size.X} height={(int)rect.Size.Y} xoffset=0 yoffset=0 xadvance={(int)rect.Size.X} page=0 chnl=15");
		}
		fntLines.Add($"char id=32 x=0 y=0 width=0 height=0 xoffset=0 yoffset=0 xadvance=8 page=0 chnl=15");

		// Write FNT temporarily
		string fntPath = ProjectSettings.GlobalizePath($"user://pharaoh_font_{fontIndex}.fnt");
		File.WriteAllText(fntPath, string.Join("\n", fntLines));

		// Load the font using Godot's bitmap font loader
		var font = new FontFile();
		Error loadErr = font.LoadBitmapFont($"user://pharaoh_font_{fontIndex}.fnt");

		if (loadErr != Error.Ok)
		{
			GD.PrintErr($"Failed to load bitmap font: {loadErr}");
		}
		else
		{
			GD.Print($"Font '{faceName}' loaded successfully with {glyphRects.Count} glyphs");
		}

		// Clean up temporary files
		try
		{
			if (File.Exists(atlasPath)) File.Delete(atlasPath);
			if (File.Exists(fntPath)) File.Delete(fntPath);
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed to clean up temp files: {e.Message}");
		}

		return font;
	}

	/// <summary>
	/// Get a font by its type. Use like: FontManager.GetFont(FontType.NormalWhiteOnDark)
	/// </summary>
	public FontFile GetFont(FontType type)
	{
		int idx = (int)type;
		if (idx >= 0 && idx < Fonts.Length && Fonts[idx] != null)
		{
			return Fonts[idx];
		}
		GD.PrintErr($"Font not found for type: {type} (index {idx})");
		return null;
	}

	/// <summary>
	/// Get a font by its name.
	/// </summary>
	public FontFile GetFont(string name)
	{
		for (int i = 0; i < FontNames.Length; i++)
		{
			if (FontNames[i] == name && Fonts[i] != null)
			{
				return Fonts[i];
			}
		}
		GD.PrintErr($"Font not found: {name}");
		return null;
	}

	private class GlyphRect
	{
		public Image Image;
		public char Char;
		public int Width;
		public int Height;
	}

	private class GlyphData
	{
		public Image Image;
		public char Char;
		public int Width;
		public int Height;
	}

	private GlyphData LoadGlyphData(SGFile sg, DataBuffer data555, int index, char c)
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

			return new GlyphData
			{
				Image = godotImage,
				Char = c,
				Width = img.Width,
				Height = img.Height
			};
		}
		catch (Exception e)
		{
			GD.PrintErr($"Failed glyph '{c}' (U+{(int)c:X4}) at index {index}: {e.Message}");
			return null;
		}
	}
}
