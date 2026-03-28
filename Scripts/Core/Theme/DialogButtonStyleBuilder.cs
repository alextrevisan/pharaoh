using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds 9-patch StyleBoxTexture styles for dialog/panel buttons (Create Family, Proceed, etc.)
/// using frame tiles from Pharaoh_General.sg3 (indices 714–729).
///
/// Each tile is 16×16px. The assembled texture is 48×48px (3×3 tiles).
/// Index 0 means transparent (skipped — background shows through).
///
/// Normal (raised bevel):
///   [714 TL][715 T ][716 TR]
///   [721 L ][  0  ][717 R ]
///   [720 BL][719 B ][718 BR]
///
/// Pressed / Hover (sunken bevel):
///   [722 TL][723 T ][724 TR]
///   [729 L ][  0  ][725 R ]
///   [728 BL][727 B ][726 BR]
///
/// TextureMargin = 16px on all sides. AxisStretchMode.Tile on both axes.
/// </summary>
public static class DialogButtonStyleBuilder
{
    private const string PharaohGeneralSg3 = "res://Data/Pharaoh_General.sg3";
    private const int TileSize = 16;

    private static readonly int[,] NormalTiles =
    {
        { 714, 715, 716 },
        { 721,   0, 717 },
        { 720, 719, 718 },
    };

    private static readonly int[,] PressedTiles =
    {
        { 722, 723, 724 },
        { 729,   0, 725 },
        { 728, 727, 726 },
    };

    /// <summary>Returns (Normal, Pressed, Hover) StyleBoxTexture styles for dialog buttons.</summary>
    public static (StyleBoxTexture Normal, StyleBoxTexture Pressed, StyleBoxTexture Hover) Build()
    {
        var normal  = CreateStyle(NormalTiles);
        var pressed = CreateStyle(PressedTiles);
        return (normal, pressed, pressed);
    }

    private static StyleBoxTexture CreateStyle(int[,] tiles)
    {
        var texture = AssembleTexture(tiles);
        if (texture == null)
        {
            GD.PrintErr("DialogButtonStyleBuilder: Failed to assemble texture, using fallback.");
            return CreateFallback();
        }

        return new StyleBoxTexture
        {
            Texture               = texture,
            TextureMarginLeft     = TileSize,
            TextureMarginRight    = TileSize,
            TextureMarginTop      = TileSize,
            TextureMarginBottom   = TileSize,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,
            AxisStretchVertical   = StyleBoxTexture.AxisStretchMode.Stretch,
            ContentMarginLeft     = 8f,
            ContentMarginRight    = 8f,
            ContentMarginTop      = 6f,
            ContentMarginBottom   = 0f,
        };
    }

    private static ImageTexture AssembleTexture(int[,] tiles)
    {
        int texSize = TileSize * 3;
        var combined = Image.CreateEmpty(texSize, texSize, false, Image.Format.Rgba8);

        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                int idx = tiles[row, col];
                if (idx <= 0)
                    continue;

                var tex = SGImageLoader.LoadImage(PharaohGeneralSg3, idx);
                if (tex == null)
                {
                    GD.PrintErr($"DialogButtonStyleBuilder: Could not load tile {idx}");
                    return null;
                }

                combined.BlitRect(
                    tex.GetImage(),
                    new Rect2I(0, 0, TileSize, TileSize),
                    new Vector2I(col * TileSize, row * TileSize)
                );
            }
        }

        return ImageTexture.CreateFromImage(combined);
    }

    private static StyleBoxTexture CreateFallback()
    {
        var img = Image.CreateEmpty(48, 48, false, Image.Format.Rgba8);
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
