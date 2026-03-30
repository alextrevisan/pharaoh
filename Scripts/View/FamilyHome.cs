using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyHome : Control
{
    private const int BackgroundIndex = 653;

    public static string FamilyName { get; set; } = string.Empty;

    public override void _Ready()
    {
        var background = GetNodeOrNull<TextureRect>("%Background");
        var bgTexture = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
        if (bgTexture != null)
        {
            background.Texture       = bgTexture;
            background.ExpandMode    = TextureRect.ExpandModeEnum.IgnoreSize;
            background.StretchMode   = TextureRect.StretchModeEnum.KeepAspectCovered;
            background.TextureFilter = TextureFilterEnum.Linear;
        }

        var title = GetNodeOrNull<Label>("%Title");
        if (title != null)
        {
            title.Text = $"{FamilyName} family";
            var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
            if (font != null) title.AddThemeFontOverride("font", font);
        }

        var hasSaves = SaveManager.FamilyHasSaves(FamilyName);
        GetNodeOrNull<Button>("%ResumeFamilyHistory").Text = hasSaves ? "Resume Family History" : "Begin Family History";
        GetNodeOrNull<Button>("%LoadSavedGame").Visible    = hasSaves;

        ApplyButtonStyles();

        GetNode<Button>("%ReturnToFamilyRegistry").Pressed += () =>
            GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
    }

    private void ApplyButtonStyles()
    {
        var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();

        foreach (var path in new[]
        {
            "%ResumeFamilyHistory", "%ChooseAMission", "%LoadSavedGame",
            "%CustomMissions", "%ReturnToFamilyRegistry"
        })
        {
            var btn = GetNodeOrNull<Button>(path);
            if (btn == null) continue;
            btn.AddThemeStyleboxOverride("normal",  normal);
            btn.AddThemeStyleboxOverride("pressed", pressed);
            btn.AddThemeStyleboxOverride("hover",   hover);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
            GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
    }
}
