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
		var letters = glyphs.ToDictionary(g => g.character, g => g.image);
		int drop    = DropOf(letters);
		glyphs = [.. glyphs, .. Missing(letters, drop)];
		if (stencil)
			foreach (var (_, image) in glyphs) PaintWhite(image);
		return glyphs.Length == 0 ? null : Build(glyphs, stencil ? StencilSpacing : 0, drop);
	}

	// Letters that the font does not have, made with the mark that another one has over or under a plain letter.
	private static readonly (char Letter, char Plain, char Marked, char Unmarked)[] Made =
		[('ã', 'a', 'ñ', 'n'), ('õ', 'o', 'ñ', 'n'), ('Ã', 'A', 'Ñ', 'N'), ('Õ', 'O', 'Ñ', 'N'), ('Ç', 'C', 'ç', 'c')];

	private static IEnumerable<(char, Image)> Missing(Dictionary<char, Image> letters, int drop)
	{
		foreach (var (letter, plain, marked, unmarked) in Made)
			if (!letters.ContainsKey(letter) && letters.TryGetValue(plain, out var body) && letters.TryGetValue(marked, out var from) && letters.TryGetValue(unmarked, out var without))
				yield return (letter, Mark(body, from, without, drop));
	}

	/// <param name="body">The plain letter.</param>
	/// <param name="marked">The one with the mark, which is lower in its drawing.</param>
	/// <param name="unmarked">The same without it.</param>
	/// <param name="drop">How much lower.</param>
	private static Image Mark(Image body, Image marked, Image unmarked, int drop)
	{
		Rect2I letter = body.GetUsedRect(), usual = unmarked.GetUsedRect(), whole = marked.GetUsedRect();
		int top = usual.Position.Y + drop, bottom = usual.End.Y + drop; // of the plain letter, where the other one is
		bool isOver = top - whole.Position.Y > whole.End.Y - bottom;
		var rows = isOver ? new Rect2I(0, whole.Position.Y, marked.GetWidth(), top - whole.Position.Y) : new Rect2I(0, bottom, marked.GetWidth(), whole.End.Y - bottom);
		var ink  = marked.GetRegion(rows).GetUsedRect(); // the mark is narrower than its letter
		var mark = new Rect2I(rows.Position + ink.Position, ink.Size);
		int x = Math.Max(0, letter.Position.X + (letter.Size.X - mark.Size.X) / 2);
		int y = Math.Max(0, mark.Position.Y + (isOver ? letter.Position.Y - usual.Position.Y : letter.End.Y - usual.End.Y));

		var made = Image.CreateEmpty(Math.Max(body.GetWidth(), x + mark.Size.X), Math.Max(body.GetHeight() + drop, y + mark.Size.Y), false, Image.Format.Rgba8);
		made.BlitRect(body, new Rect2I(Vector2I.Zero, body.GetSize()), new Vector2I(0, drop));
		made.BlendRect(marked, mark, new Vector2I(x, y));
		return made;
	}

	/// <summary>The drawings of the letters that are not in <see cref="BasicCharacters"/> start higher over the line than the others, to have room for their marks.</summary>
	private static int DropOf(Dictionary<char, Image> letters) => letters.TryGetValue('á', out var marked) && letters.TryGetValue('a', out var plain)
		? marked.GetUsedRect().End.Y - plain.GetUsedRect().End.Y : 0;

	private static void PaintWhite(Image image)
	{
		for (int y = 0; y < image.GetHeight(); y++)
			for (int x = 0; x < image.GetWidth(); x++)
				image.SetPixel(x, y, new Color(1, 1, 1, image.GetPixel(x, y).A));
	}

	private static FontFile Build((char Character, Image Image)[] glyphs, int spacing, int drop)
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
			AddGlyph(font, size, character, area, area.Size.X + spacing, height + (BasicCharacters.Contains(character) ? 0 : drop));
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
