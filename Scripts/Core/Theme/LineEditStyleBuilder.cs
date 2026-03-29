using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds a Godot StyleBoxTexture 9-patch for LineEdit controls,
/// using the same border tileset as the list box (tiles 645–693)
/// but with smaller margins — the border reads as a thin frame at text-input scale.
///
/// Assembled texture: 112×112px (7×7 tiles of 16×16px).
/// TextureMargin: 16px on all sides (one tile).
/// ContentMargin: 2px inset inside the border (no extra padding).
/// </summary>
public static class LineEditStyleBuilder
{

    private const int TileSize  = 16;
    private const int TileStart = 645;
    private const int TileCols  = 7;
    private const int TileRows  = 7;

    public static StyleBoxTexture Build()
    {
        var assembled = AssembleTexture();
        if (assembled == null)
        {
            GD.PrintErr("LineEditStyleBuilder: Failed to assemble texture, returning flat fallback.");
            return CreateFallback();
        }

        return new StyleBoxTexture
        {
            Texture               = assembled,
            TextureMarginLeft     = TileSize,
            TextureMarginRight    = TileSize,
            TextureMarginTop      = TileSize,
            TextureMarginBottom   = TileSize,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,
            AxisStretchVertical   = StyleBoxTexture.AxisStretchMode.Tile,
            // Tight content margins — just enough so text doesn't clip the border
            ContentMarginLeft     = TileSize,
            ContentMarginRight    = TileSize,
            ContentMarginTop      = 3f,
            ContentMarginBottom   = 3f,
        };
    }

    private static ImageTexture AssembleTexture()
    {
        int texSize = TileCols * TileSize;
        var combined = Image.CreateEmpty(texSize, texSize, false, Image.Format.Rgba8);

        for (int row = 0; row < TileRows; row++)
            for (int col = 0; col < TileCols; col++)
                BlitTileAt(combined, TileStart + row * TileCols + col,
                           pixelX: col * TileSize, pixelY: row * TileSize);

        return ImageTexture.CreateFromImage(combined);
    }

    private static void BlitTileAt(Image target, int tileIndex, int pixelX, int pixelY)
    {
        var tex = SGImageLoader.LoadImage(PharaohFiles.General, tileIndex);
        if (tex == null)
        {
            GD.PrintErr($"LineEditStyleBuilder: Could not load tile {tileIndex}");
            return;
        }
        target.BlitRect(tex.GetImage(), new Rect2I(0, 0, TileSize, TileSize), new Vector2I(pixelX, pixelY));
    }

    private static StyleBoxTexture CreateFallback()
    {
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0.4f, 0.25f, 0.1f));
        return new StyleBoxTexture
        {
            Texture             = ImageTexture.CreateFromImage(img),
            TextureMarginLeft   = 4,
            TextureMarginRight  = 4,
            TextureMarginTop    = 4,
            TextureMarginBottom = 4,
        };
    }
}
