using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds a Godot StyleBoxTexture 9-patch from Pharaoh_General.sg3 panel border tiles.
///
/// Tile layout — 12 columns × 12 rows, each tile 16×16px:
///   Row  0 (501–512): top border    — col 0 = top-left corner, cols 1–10 = top edge (10 colour variants), col 11 = top-right corner
///   Row  1 (513–524): mid A         — col 0 = left edge, cols 1–10 = fill, col 11 = right edge
///   Row  2 (525–536): mid B         — colour variant 2
///   Row  3 (537–548): mid C         — colour variant 3
///   Row  4 (549–560): mid D         — colour variant 4
///   Row 11 (633–644): bottom border — col 0 = btm-left corner, cols 1–10 = btm edge (10 colour variants), col 11 = btm-right corner
///
/// Both the horizontal edges (top/bottom, 10 tiles wide) and the vertical edges (left/right, 4 tiles tall)
/// cycle through colour variants, so the assembled texture must include the full cycle on every axis.
///
/// Assembled texture: 12 cols × 6 rows = 192×96px
///   [TL][top-edge×10][TR]          row 0 — 1 tile tall, top border
///   [L-A][fill][R-A]               rows 1–4 — 4 tiles tall, mid colour cycle  (tiled vertically)
///   [L-B][fill][R-B]
///   [L-C][fill][R-C]
///   [L-D][fill][R-D]
///   [BL][btm-edge×10][BR]          row 5 — 1 tile tall, bottom border
///
/// TextureMargins: left=16, right=16, top=16, bottom=16 (one tile each).
/// AxisStretchMode.Tile on both axes lets Godot repeat the multi-tile border strips.
/// </summary>
public static class PanelStyleBuilder
{
    private const string PharaohGeneralSg3 = "res://Data/Pharaoh_General.sg3";

    private const int TileSize   = 16;
    private const int TileStart  = 501;
    private const int TileCols   = 12;
    private const int EdgeTiles  = 10; // cols 1–10, the repeating colour strip

    // Row 0: top border corners
    private const int IdxTopLeft  = TileStart + 0 * TileCols + 0;   // 501
    private const int IdxTopRight = TileStart + 0 * TileCols + 11;  // 512

    // Row 11: bottom border corners
    private const int IdxBtmLeft  = TileStart + 11 * TileCols + 0;  // 633
    private const int IdxBtmRight = TileStart + 11 * TileCols + 11; // 644

    /// <summary>
    /// Creates a tiling 9-patch StyleBoxTexture from the Pharaoh panel border tiles.
    /// </summary>
    /// <param name="contentPaddingH">Extra horizontal content padding beyond the 16px border.</param>
    /// <param name="contentPaddingV">Extra vertical content padding beyond the 16px border.</param>
    public static StyleBoxTexture Build(float contentPaddingH = 4f, float contentPaddingV = 4f)
    {
        var assembled = AssemblePanelTexture();
        if (assembled == null)
        {
            GD.PrintErr("PanelStyleBuilder: Failed to assemble panel texture, returning flat fallback.");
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
    /// Assembles a 192×96px texture (12 cols × 6 rows of 16×16 tiles).
    ///
    /// Column layout:  [corner(1)] [edge×10] [corner(1)]  — 12 cols total
    /// Row layout:     [top(1)] [mid-A..D(4)] [bottom(1)] — 6 rows total
    ///
    /// The 10-tile horizontal edge strip tiles horizontally.
    /// The 4-tile vertical mid strip tiles vertically.
    /// </summary>
    private static ImageTexture AssemblePanelTexture()
    {
        int texW = TileCols * TileSize;         // 192px — 12 cols
        int texH = 6 * TileSize;                // 96px  — top + 4 mid + bottom
        var combined = Image.CreateEmpty(texW, texH, false, Image.Format.Rgba8);

        // --- Top border row (row 0) ---
        BlitTileAt(combined, IdxTopLeft,  pixelX: 0,                              pixelY: 0);
        for (int e = 0; e < EdgeTiles; e++)
            BlitTileAt(combined, TileStart + 0 * TileCols + 1 + e,               // 502–511
                       pixelX: (1 + e) * TileSize, pixelY: 0);
        BlitTileAt(combined, IdxTopRight, pixelX: 11 * TileSize,                 pixelY: 0);

        // --- Middle rows (rows 1–4): left edge, fill, right edge ---
        for (int m = 0; m < 4; m++)
        {
            int srcRow = 1 + m;
            int destY  = (1 + m) * TileSize;

            // Left edge (col 0 of src row)
            BlitTileAt(combined, TileStart + srcRow * TileCols + 0,  pixelX: 0,             pixelY: destY);
            // Right edge (col 11 of src row)
            BlitTileAt(combined, TileStart + srcRow * TileCols + 11, pixelX: 11 * TileSize, pixelY: destY);
        }

        // --- Bottom border row (row 5) ---
        BlitTileAt(combined, IdxBtmLeft,  pixelX: 0,                              pixelY: 5 * TileSize);
        for (int e = 0; e < EdgeTiles; e++)
            BlitTileAt(combined, TileStart + 11 * TileCols + 1 + e,               // 634–643
                       pixelX: (1 + e) * TileSize, pixelY: 5 * TileSize);
        BlitTileAt(combined, IdxBtmRight, pixelX: 11 * TileSize,                 pixelY: 5 * TileSize);

        // --- Center fill: cols 1–10, rows 1–4 — blit fill tiles directly (160×64px) ---
        for (int m = 0; m < 4; m++)
        {
            int srcRow = 1 + m;
            int destY  = (1 + m) * TileSize;
            for (int e = 0; e < EdgeTiles; e++)
                BlitTileAt(combined, TileStart + srcRow * TileCols + 1 + e,
                           pixelX: (1 + e) * TileSize, pixelY: destY);
        }

        return ImageTexture.CreateFromImage(combined);
    }

    private static void BlitTileAt(Image target, int tileIndex, int pixelX, int pixelY)
    {
        var tex = SGImageLoader.LoadImage(PharaohGeneralSg3, tileIndex);
        if (tex == null)
        {
            GD.PrintErr($"PanelStyleBuilder: Could not load tile {tileIndex}");
            return;
        }
        target.BlitRect(tex.GetImage(), new Rect2I(0, 0, TileSize, TileSize), new Vector2I(pixelX, pixelY));
    }

    private static StyleBoxTexture CreateFallback()
    {
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        img.Fill(new Color(0.6f, 0.35f, 0.1f));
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
