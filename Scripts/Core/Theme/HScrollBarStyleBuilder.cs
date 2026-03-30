using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// Builds HScrollBar styles using textures from Pharaoh_General.
/// </summary>
public static class HScrollBarStyleBuilder
{
    private const int Increment        = 21;
    private const int IncrementHover   = 21;
    private const int IncrementPressed = 20;
    private const int Decrement        = 19;
    private const int DecrementHover   = 19;
    private const int DecrementPressed = 18;
    private const int Grabber          = 260;
    private const int FixedSize        = 26;

    public static void Apply(Godot.Theme theme)
    {
        // Icons
        theme.SetIcon("increment",           "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, Increment));
        theme.SetIcon("increment_highlight", "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, IncrementHover));
        theme.SetIcon("increment_pressed",   "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, IncrementPressed));
        theme.SetIcon("decrement",           "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, Decrement));
        theme.SetIcon("decrement_highlight", "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, DecrementHover));
        theme.SetIcon("decrement_pressed",   "HScrollBar", SGImageLoader.LoadImage(PharaohFiles.General, DecrementPressed));

        // Styles
        var trackStyle = ListBoxStyleBuilder.Build();
        theme.SetStylebox("scroll",       "HScrollBar", trackStyle);
        theme.SetStylebox("scroll_focus", "HScrollBar", trackStyle);

        // Grabber: uses tile 260, fixed at 26x26
        var grabberTexture = SGImageLoader.LoadImage(PharaohFiles.General, Grabber);
        var grabberStyle = new StyleBoxTexture
        {
            Texture = grabberTexture,
            TextureMarginLeft   = 0,
            TextureMarginRight  = 0,
            TextureMarginTop    = 0,
            TextureMarginBottom = 0,
            ContentMarginLeft   = 2f,
            ContentMarginRight  = 2f,
            ContentMarginTop    = 2f,
            ContentMarginBottom = 2f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical   = StyleBoxTexture.AxisStretchMode.Stretch,
        };
        
        theme.SetStylebox("grabber",           "HScrollBar", grabberStyle);
        theme.SetStylebox("grabber_highlight", "HScrollBar", grabberStyle);
        theme.SetStylebox("grabber_pressed",   "HScrollBar", grabberStyle);

        // Constants to force the 26px size
        theme.SetConstant("grabber_min_length", "HScrollBar", FixedSize);
        // This ensures the scrollbar itself has enough height for the 26px grabber
        trackStyle.ContentMarginTop = FixedSize / 2f;
        trackStyle.ContentMarginBottom = FixedSize / 2f;
    }
}
