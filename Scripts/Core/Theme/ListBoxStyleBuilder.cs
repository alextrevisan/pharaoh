using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds a Godot StyleBoxTexture 9-patch for the Pharaoh list/scroll box,
/// using tiles 645–693 from Pharaoh_General.sg3.
///
/// Tile layout — 7 columns × 7 rows, each tile 16×16px (indices 645–693):
///   Row 0: 645(TL)  646–650(top edge ×5)   651(TR)
///   Row 1: 652(L)   653–657(fill)           658(R)
///   Row 2: 659(L)   660–664(fill)           665(R)
///   Row 3: 666(L)   667–671(fill)           672(R)
///   Row 4: 673(L)   674–678(fill)           679(R)
///   Row 5: 680(L)   681–685(fill)           686(R)
///   Row 6: 687(BL)  688–692(btm edge ×5)   693(BR)
///
/// Assembled texture: 7 cols × 7 rows = 112×112px.
/// TextureMargins: 16px on all sides (one tile).
/// AxisStretchMode.Tile repeats the 5-tile edge strips and the 5×5 fill block.
/// </summary>
public static class ListBoxStyleBuilder
{
    private const string PharaohGeneralSg3 = "res://Data/Pharaoh_General.sg3";

    private const int TileSize  = 16;
    private const int TileStart = 645;
    private const int TileCols  = 7;
    private const int TileRows  = 7;

    /// <summary>
    /// Creates a tiling 9-patch StyleBoxTexture for the Pharaoh list box border.
    /// </summary>
    public static StyleBoxTexture Build(float contentPaddingH = 2f, float contentPaddingV = 2f)
    {
        var assembled = AssembleTexture();
        if (assembled == null)
        {
            GD.PrintErr("ListBoxStyleBuilder: Failed to assemble texture, returning flat fallback.");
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
            ContentMarginLeft     = TileSize + contentPaddingH,
            ContentMarginRight    = TileSize + contentPaddingH,
            ContentMarginTop      = TileSize + contentPaddingV,
            ContentMarginBottom   = TileSize + contentPaddingV,
        };
    }

    /// <summary>
    /// Assembles a 112×112px texture (7×7 tiles) with all border and fill tiles.
    /// </summary>
    private static ImageTexture AssembleTexture()
    {
        int texSize = TileCols * TileSize; // 112px
        var combined = Image.CreateEmpty(texSize, texSize, false, Image.Format.Rgba8);

        for (int row = 0; row < TileRows; row++)
            for (int col = 0; col < TileCols; col++)
                BlitTileAt(combined, TileStart + row * TileCols + col,
                           pixelX: col * TileSize, pixelY: row * TileSize);

        return ImageTexture.CreateFromImage(combined);
    }

    private static void BlitTileAt(Image target, int tileIndex, int pixelX, int pixelY)
    {
        var tex = SGImageLoader.LoadImage(PharaohGeneralSg3, tileIndex);
        if (tex == null)
        {
            GD.PrintErr($"ListBoxStyleBuilder: Could not load tile {tileIndex}");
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
            TextureMarginLeft   = 8,
            TextureMarginRight  = 8,
            TextureMarginTop    = 8,
            TextureMarginBottom = 8,
        };
    }
}
