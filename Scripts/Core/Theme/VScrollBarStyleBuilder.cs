using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds VScrollBar styles using textures from Pharaoh_General.
/// Decrement (up): 394 normal, 395 hover, 396 pressed.
/// Increment (down): 398 normal, 399 hover, 400 pressed.
/// Grabber: index 260 (all states), fixed at 26×26.
/// </summary>
public static class VScrollBarStyleBuilder
{
    private const int Increment        = 398;
    private const int IncrementHover   = 399;
    private const int IncrementPressed = 400;
    private const int Decrement        = 394;
    private const int DecrementHover   = 395;
    private const int DecrementPressed = 396;
    private const int Grabber          = 260;
    private const int FixedSize        = 26;

    public static void Apply(Godot.Theme theme)
    {
        // Icons
        theme.SetIcon("increment",           "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, Increment));
        theme.SetIcon("increment_highlight", "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, IncrementHover));
        theme.SetIcon("increment_pressed",   "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, IncrementPressed));
        theme.SetIcon("decrement",           "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, Decrement));
        theme.SetIcon("decrement_highlight", "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, DecrementHover));
        theme.SetIcon("decrement_pressed",   "VScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, DecrementPressed));

        // Styles
        var trackStyle = ListBoxStyleBuilder.Build();
        trackStyle.ContentMarginLeft   = FixedSize / 2f;
        trackStyle.ContentMarginRight  = FixedSize / 2f;
        trackStyle.ContentMarginTop    = 0;
        trackStyle.ContentMarginBottom = 0;
        theme.SetStylebox("scroll",       "VScrollBar", trackStyle);
        theme.SetStylebox("scroll_focus", "VScrollBar", trackStyle);

        // Grabber: same texture for all three states
        var grabberTexture = SGImageLoader.LoadImage(PharaohFiles.General, Grabber);
        var grabberStyle = new StyleBoxTexture
        {
            Texture               = grabberTexture,
            TextureMarginLeft     = 0,
            TextureMarginRight    = 0,
            TextureMarginTop      = 0,
            TextureMarginBottom   = 0,
            ContentMarginLeft     = FixedSize / 2f,
            ContentMarginRight    = FixedSize / 2f,
            ContentMarginTop      = FixedSize / 2f,
            ContentMarginBottom   = FixedSize / 2f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical   = StyleBoxTexture.AxisStretchMode.Stretch,
        };

        theme.SetStylebox("grabber",           "VScrollBar", grabberStyle);
        theme.SetStylebox("grabber_highlight", "VScrollBar", grabberStyle);
        theme.SetStylebox("grabber_pressed",   "VScrollBar", grabberStyle);

        theme.SetConstant("grabber_min_length", "VScrollBar", FixedSize);
    }
}
