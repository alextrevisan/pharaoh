using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds a Godot StyleBoxTexture for buttons from Pharaoh_General.sg3 button tiles.
///
/// Button layout — 3 parts (left, middle, right):
///   Normal state:  221 (left), 222 (middle), 223 (right)
///   Pressed state: 224 (left), 225 (middle), 226 (right)
///
/// The middle part stretches horizontally to fit button width.
/// </summary>
public static class ButtonStyleBuilder
{
    private const string PharaohGeneralSg3 = "res://Data/Pharaoh_General.sg3";

    // Normal state indices
    private const int ButtonNormalLeftIndex = 221;
    private const int ButtonNormalMiddleIndex = 222;
    private const int ButtonNormalRightIndex = 223;

    // Pressed state indices
    private const int ButtonPressedLeftIndex = 224;
    private const int ButtonPressedMiddleIndex = 225;
    private const int ButtonPressedRightIndex = 226;

    /// <summary>
    /// Creates button styles (normal and pressed) for use in a Theme.
    /// </summary>
    /// <returns>A tuple containing (normalStyle, pressedStyle, hoverStyle)</returns>
    public static (StyleBoxTexture Normal, StyleBoxTexture Pressed, StyleBoxTexture Hover) Build()
    {
        var normalStyle = CreateButtonStyle(
            ButtonNormalLeftIndex,
            ButtonNormalMiddleIndex,
            ButtonNormalRightIndex
        );

        var pressedStyle = CreateButtonStyle(
            ButtonPressedLeftIndex,
            ButtonPressedMiddleIndex,
            ButtonPressedRightIndex
        );

        // Hover uses pressed style for visual feedback
        return (normalStyle, pressedStyle, pressedStyle);
    }

    private static StyleBoxTexture CreateButtonStyle(int leftIndex, int middleIndex, int rightIndex)
    {
        var left = SGImageLoader.LoadImage(PharaohGeneralSg3, leftIndex);
        var middle = SGImageLoader.LoadImage(PharaohGeneralSg3, middleIndex);
        var right = SGImageLoader.LoadImage(PharaohGeneralSg3, rightIndex);

        if (left == null || middle == null || right == null)
        {
            GD.PrintErr("ButtonStyleBuilder: Could not load button parts, returning fallback");
            return CreateFallback();
        }

        var leftWidth = left.GetWidth();
        var rightWidth = right.GetWidth();
        var height = left.GetHeight();
        var middleWidth = middle.GetWidth();
        var minTotalWidth = leftWidth + middleWidth + rightWidth;

        var texture = CombineButtonParts(left, middle, right, minTotalWidth, height);

        return new StyleBoxTexture
        {
            Texture = texture,
            TextureMarginLeft = leftWidth,
            TextureMarginRight = rightWidth,
            TextureMarginTop = 4,
            TextureMarginBottom = 0,
        };
    }

    private static ImageTexture CombineButtonParts(ImageTexture left, ImageTexture middle, ImageTexture right, int totalWidth, int height)
    {
        var leftWidth = left.GetWidth();
        var rightWidth = right.GetWidth();
        var middleWidth = middle.GetWidth();
        var middleStretchWidth = totalWidth - leftWidth - rightWidth;

        var combinedImage = Image.CreateEmpty(totalWidth, height, false, Image.Format.Rgba8);

        // Blit left part
        BlitImage(combinedImage, left.GetImage(), 0, 0);

        // Stretch middle part
        var middleImage = middle.GetImage();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < middleStretchWidth; x++)
            {
                int srcX = (x * middleWidth) / middleStretchWidth;
                combinedImage.SetPixel(leftWidth + x, y, middleImage.GetPixel(srcX, y));
            }
        }

        // Blit right part
        BlitImage(combinedImage, right.GetImage(), totalWidth - rightWidth, 0);

        return ImageTexture.CreateFromImage(combinedImage);
    }

    private static void BlitImage(Image target, Image source, int startX, int startY)
    {
        for (int y = 0; y < source.GetHeight(); y++)
        {
            for (int x = 0; x < source.GetWidth(); x++)
            {
                target.SetPixel(startX + x, startY + y, source.GetPixel(x, y));
            }
        }
    }

    private static StyleBoxTexture CreateFallback()
    {
        var img = Image.CreateEmpty(100, 40, false, Image.Format.Rgba8);
        img.Fill(new Color(0.6f, 0.35f, 0.1f));
        return new StyleBoxTexture
        {
            Texture = ImageTexture.CreateFromImage(img),
            TextureMarginLeft = 10,
            TextureMarginRight = 10,
            TextureMarginTop = 4,
            TextureMarginBottom = 0,
        };
    }
}
