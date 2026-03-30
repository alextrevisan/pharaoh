using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds VScrollBar styles using textures from Pharaoh_General.
/// </summary>
public static class VScrollBarStyleBuilder
{
    private const int Increment        = 17;
    private const int IncrementHover   = 17;
    private const int IncrementPressed = 16;
    private const int Decrement        = 15;
    private const int DecrementHover   = 15;
    private const int DecrementPressed = 14;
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
        // This ensures the scrollbar itself has enough width for the 26px grabber
        trackStyle.ContentMarginLeft = FixedSize / 2f;
        trackStyle.ContentMarginRight = FixedSize / 2f;
        trackStyle.ContentMarginTop = 0;
        trackStyle.ContentMarginBottom = 0;
        theme.SetStylebox("scroll",       "VScrollBar", trackStyle);
        theme.SetStylebox("scroll_focus", "VScrollBar", trackStyle);

        // Grabber: uses tile 260, fixed at 26x26
        var grabberTexture = SGImageLoader.LoadImage(PharaohFiles.General, Grabber);
        var grabberStyle = new StyleBoxTexture
        {
            Texture = grabberTexture,
            TextureMarginLeft   = 0,
            TextureMarginRight  = 0,
            TextureMarginTop    = 0,
            TextureMarginBottom = 0,
            // Forcing the content margin to half of the fixed size to center/fill the 26px area
            ContentMarginLeft   = FixedSize / 2f,
            ContentMarginRight  = FixedSize / 2f,
            ContentMarginTop    = FixedSize / 2f,
            ContentMarginBottom = FixedSize / 2f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical   = StyleBoxTexture.AxisStretchMode.Stretch,
        };
        
        theme.SetStylebox("grabber",           "VScrollBar", grabberStyle);
        theme.SetStylebox("grabber_highlight", "VScrollBar", grabberStyle);
        theme.SetStylebox("grabber_pressed",   "VScrollBar", grabberStyle);

        // Constants to force the 26px size
        theme.SetConstant("grabber_min_length", "VScrollBar", FixedSize);
        
    }
}
