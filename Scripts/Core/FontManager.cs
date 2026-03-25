using Godot;
using System;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using System.IO;

public partial class FontManager : Node
{
    public static FontManager Instance { get; private set; }

    public const string CharsBase = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890!\"%*()-+=:;'?\\/,._";
    public const string CharsExtended = "äáàâëéèêïíìîöóòôüúùûçñæßÄÉÜÑÆŒœÁÂÀÊÈÍÎÌÓÔÒÖÚÛÙ¡¿^°ÅØåø";
    public static readonly string CharsFull = CharsBase + CharsExtended;

    public FontFile[] Fonts = new FontFile[12];

    public override void _Ready()
    {
        Instance = this;
        LoadFonts();
    }

    private void LoadFonts()
    {
        string sgPath = ProjectSettings.GlobalizePath("res://Pharaoh/Data/Pharaoh_Fonts.sg3");
        string pixelPath = sgPath.Replace(".sg3", ".555");

        if (!File.Exists(sgPath))
        {
            GD.PrintErr("Font metadata not found: " + sgPath);
            return;
        }

        try
        {
            var sg = SGFile.FromPath(sgPath);
            var data555 = new DataBuffer(File.ReadAllBytes(pixelPath));

            // Basic Fonts (80 chars each)
            Fonts[0] = CreateFont(sg, data555, 26, CharsBase, 80);
            Fonts[1] = CreateFont(sg, data555, 106, CharsBase, 80);

            // Extended Fonts (134 chars each)
            int[] startIndices = { 200, 334, 468, 602, 736, 870, 1004, 1138, 1272, 1406 };
            for (int i = 0; i < startIndices.Length; i++)
            {
                Fonts[i + 2] = CreateFont(sg, data555, startIndices[i], CharsFull, 134);
            }

            GD.Print("All Pharaoh fonts loaded successfully.");
        }
        catch (Exception e)
        {
            GD.PrintErr($"Critical error loading fonts: {e.Message}");
        }
    }

    private FontFile CreateFont(SGFile sg, DataBuffer data555, int startIdx, string characterSet, int expectedLength)
    {
        if (characterSet.Length != expectedLength)
        {
            GD.PrintErr($"Invalid charset length: {characterSet.Length}, expected {expectedLength}");
        }

        var font = new FontFile();
        int fontSize = 16;
        Vector2I size = new Vector2I(fontSize, 0);

        // First pass: collect all glyph images and calculate atlas size
        var glyphData = new List<GlyphData>();
        int atlasWidth = 0;
        int atlasHeight = 0;
        int maxRowHeight = 0;

        for (int i = 0; i < characterSet.Length; i++)
        {
            int spriteIdx = startIdx + i;
            char c = characterSet[i];
            var data = LoadGlyphData(sg, data555, spriteIdx, c);
            if (data != null && data.Image != null)
            {
                glyphData.Add(data);
                atlasWidth += data.Width + 1; // +1 for padding
                maxRowHeight = Math.Max(maxRowHeight, data.Height);
            }
        }

        GD.Print($"CreateFont: startIdx={startIdx}, glyphs={glyphData.Count}, atlasWidth={atlasWidth}, maxRowHeight={maxRowHeight}");

        // Calculate atlas dimensions (wrap to multiple rows if needed)
        const int maxAtlasWidth = 2048;
        if (atlasWidth > maxAtlasWidth)
        {
            // Need multiple rows
            int rows = (atlasWidth + maxAtlasWidth - 1) / maxAtlasWidth;
            atlasWidth = maxAtlasWidth;
            atlasHeight = maxRowHeight * rows;
        }
        else
        {
            atlasHeight = maxRowHeight;
        }

        GD.Print($"Atlas final size: {atlasWidth}x{atlasHeight}");

        // Create atlas texture
        var atlasImage = Image.CreateEmpty(atlasWidth, atlasHeight, false, Image.Format.Rgba8);
        int x = 0, y = 0;
        int currentRowHeight = 0;

        foreach (var glyph in glyphData)
        {
            if (x + glyph.Width > atlasWidth)
            {
                x = 0;
                y += currentRowHeight + 1;
                currentRowHeight = 0;
            }

            // Blit glyph into atlas
            for (int gy = 0; gy < glyph.Height; gy++)
            {
                for (int gx = 0; gx < glyph.Width; gx++)
                {
                    var color = glyph.Image.GetPixel(gx, gy);
                    atlasImage.SetPixel(x + gx, y + gy, color);
                }
            }

            glyph.AtlasX = x;
            glyph.AtlasY = y;

            x += glyph.Width + 1;
            currentRowHeight = Math.Max(currentRowHeight, glyph.Height);
        }

        // Set texture at index 0
        font.SetTextureImage(0, size, 0, atlasImage);

        // Second pass: set glyph metrics using atlas UVs
        foreach (var glyph in glyphData)
        {
            int unicode = (int)glyph.Char;
            
            font.SetGlyphAdvance(0, fontSize, unicode, new Vector2(glyph.Width + 1, 0));
            font.SetGlyphOffset(0, size, unicode, new Vector2(0, -glyph.Height + 2));
            font.SetGlyphSize(0, size, unicode, new Vector2(glyph.Width, glyph.Height));
            font.SetGlyphTextureIdx(0, size, unicode, 0);
            font.SetGlyphUVRect(0, size, unicode, new Rect2(glyph.AtlasX, glyph.AtlasY, glyph.Width, glyph.Height));
        }

        // Space fallback if not in charset
        if (!font.HasChar(' '))
        {
            font.SetGlyphAdvance(0, fontSize, ' ', new Vector2(fontSize / 2, 0));
        }

        GD.Print($"Font created with {glyphData.Count} glyphs, texture count: {font.GetTextureCount(0, size)}");

        return font;
    }

    private class GlyphData
    {
        public Image Image;
        public char Char;
        public int Width;
        public int Height;
        public int AtlasX;
        public int AtlasY;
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
