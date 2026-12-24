using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Original fonts, used in the theme as vfs://Pharaoh_Fonts.sg3/NormalYellow.fnt.
/// Color is part of the letter drawings, so each color is a font. Only the Small ones are black stencils
/// that the game tints: here they come out white, so the theme gives the color and the shadow.
/// </summary>
public static class PharaohFont
{
	private const string Prefix = "vfs://Pharaoh_Fonts.sg3/";
	private const string Suffix = ".fnt";
	private const int FontSize = 16;
	private const int LineGap = 1;
	private const string StencilPrefix = "Small";
	private const int StencilSpacing = 2;
	private const int NormalHeight = 20;

	// Order of the drawings in the .sg3.
	public const string BasicCharacters =
		"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890!\"%*()-+=:;'?\\/,._";
	public const string AllCharacters =
		BasicCharacters + "äáàâëéèêïíìîöóòôüúùûçñæßÄÉÜÑÆŒœÁÂÀÊÈÍÎÌÓÔÒÖÚÛÙ¡¿^°ÅØåø";

	private static readonly Dictionary<string, (int First, string Characters)> Fonts = new()
	{
		["Base0"]              = (26,   BasicCharacters),
		["Base1"]              = (106,  BasicCharacters),
		["SmallPlain"]         = (200,  AllCharacters),
		["NormalBlackOnLight"] = (334,  AllCharacters),
		["NormalWhiteOnDark"]  = (468,  AllCharacters),
		["NormalYellow"]       = (602,  AllCharacters),
		["NormalBlue"]         = (736,  AllCharacters),
		["LargeBlackOnLight"]  = (870,  AllCharacters),
		["LargeBlackOnDark"]   = (1004, AllCharacters),
		["SmallOutlined"]      = (1138, AllCharacters),
		["NormalBlackOnDark"]  = (1272, AllCharacters),
		["SmallShaded"]        = (1406, AllCharacters),
	};

	/// <summary>All the fonts, in .sg3 order.</summary>
	public static FontFile[] LoadAll() => Fonts.Keys.Select(name => Load(Prefix + name + Suffix)).ToArray();

	public static bool IsFontPath(string path) => path.StartsWith(Prefix) && path.EndsWith(Suffix);

	/// <returns>The font, or null if the name does not exist or the game files are missing</returns>
	public static FontFile Load(string path)
	{
		if (!IsFontPath(path) || !Fonts.TryGetValue(path[Prefix.Length..^Suffix.Length], out var source))
		{
			GD.PrintErr($"PharaohFont: unknown font: {path}");
			return null;
		}
		if (GameFolder.Resolve(PharaohFiles.Fonts) == null) return null;

		bool stencil = path[Prefix.Length..].StartsWith(StencilPrefix);

		var glyphs = source.Characters
			.Select((character, i) => (character, image: SGImageLoader.LoadPixels(PharaohFiles.Fonts, source.First + i)))
			.Where(g => g.image != null)
			.ToArray();
		if (stencil)
			foreach (var (_, image) in glyphs) PaintWhite(image);
		return glyphs.Length == 0 ? null : Build(glyphs, stencil ? StencilSpacing : 0);
	}

	private static void PaintWhite(Image image)
	{
		for (int y = 0; y < image.GetHeight(); y++)
			for (int x = 0; x < image.GetWidth(); x++)
				image.SetPixel(x, y, new Color(1, 1, 1, image.GetPixel(x, y).A));
	}

	private static FontFile Build((char Character, Image Image)[] glyphs, int spacing)
	{
		int height = glyphs.Max(g => g.Image.GetHeight());
		var atlas  = Image.CreateEmpty(glyphs.Sum(g => g.Image.GetWidth()), height, false, Image.Format.Rgba8);
		var size   = new Vector2I(FontSize, 0);

		var font = new FontFile
		{
			FixedSize    = FontSize,
			Antialiasing = TextServer.FontAntialiasing.None,
			Hinting      = TextServer.Hinting.None,
		};
		font.SetCacheAscent(0, FontSize, height);
		font.SetCacheDescent(0, FontSize, LineGap);

		int x = 0;
		foreach (var (character, image) in glyphs)
		{
			var area = new Rect2I(x, 0, image.GetSize());
			atlas.BlitRect(image, new Rect2I(Vector2I.Zero, area.Size), area.Position);
			AddGlyph(font, size, character, area, area.Size.X + spacing, height);
			x += area.Size.X;
		}
		AddGlyph(font, size, ' ', new Rect2I(), height > NormalHeight ? 8 : 6, height);

		font.SetTextureImage(0, size, 0, atlas);
		return font;
	}

	private static void AddGlyph(FontFile font, Vector2I size, char character, Rect2I area, int advance, int ascent)
	{
		font.SetGlyphAdvance(0, FontSize, character, new Vector2(advance, 0));
		font.SetGlyphOffset(0, size, character, new Vector2(0, -ascent));
		font.SetGlyphSize(0, size, character, area.Size);
		font.SetGlyphUVRect(0, size, character, area);
		font.SetGlyphTextureIdx(0, size, character, 0);
	}
}
