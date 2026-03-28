using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class EnterFamilyName : Control
{
    private const string PharaohUnloadedSg3 = "res://Data/Pharaoh_Unloaded.sg3";
    private const string PharaohGeneralSg3  = "res://Data/Pharaoh_General.sg3";
    private const int BackgroundIndex = 653;

    private static readonly string[] EgyptianNames =
    [
        "Amunet", "Ankhesenamun", "Bastet", "Hatshepsut", "Isis",
        "Kiya", "Merit", "Nefertari", "Nefertiti", "Amenhotep",
        "Djoser", "Horemheb", "Imhotep", "Khafre", "Khufu",
        "Mentuhotep", "Narmer", "Ramesses", "Senusret", "Thutmose",
        "Tutankhamun", "Ahmose", "Akhenaten", "Merneptah", "Seti",
    ];

    private LineEdit _nameInput;
    private CheckBox _egyptianNameCheck;

    public override void _Ready()
    {
        var background     = GetNodeOrNull<TextureRect>("%Background");
        _nameInput         = GetNodeOrNull<LineEdit>("%FamilyNameInput");
        _egyptianNameCheck = GetNodeOrNull<CheckBox>("%ChooseEgyptianName");

        var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
        if (bgTexture != null)
        {
            background.Texture       = bgTexture;
            background.ExpandMode    = TextureRect.ExpandModeEnum.IgnoreSize;
            background.StretchMode   = TextureRect.StretchModeEnum.KeepAspectCovered;
            background.TextureFilter = TextureFilterEnum.Linear;
        }

        ApplyStyles();

        _egyptianNameCheck.Toggled += OnEgyptianNameToggled;
        GetNode<TextureButton>("%ContinueButton").Pressed += OnContinuePressed;

        _nameInput.GrabFocus();
    }

    private void ApplyStyles()
    {
        // Title: LargeBlackOnLight font
        var title = GetNodeOrNull<Label>("%Title");
        if (title != null)
        {
            var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
            if (font != null)
                title.AddThemeFontOverride("font", font);
        }

        // Arrow TextureButton: normal=326, hover/pressed=327
        var continueBtn = GetNodeOrNull<TextureButton>("%ContinueButton");
        if (continueBtn != null)
        {
            var texNormal  = SGImageLoader.LoadImage(PharaohGeneralSg3, 326);
            var texPressed = SGImageLoader.LoadImage(PharaohGeneralSg3, 327);

            if (texNormal  != null) continueBtn.TextureNormal  = texNormal;
            if (texPressed != null)
            {
                continueBtn.TexturePressed = texPressed;
                continueBtn.TextureHover   = texPressed;
            }
        }

        // LineEdit: parchment-coloured background, thin dark border
        if (_nameInput != null)
        {
            var style = new StyleBoxFlat
            {
                BgColor           = new Color(0.82f, 0.72f, 0.52f, 1f),
                BorderWidthLeft   = 1,
                BorderWidthTop    = 1,
                BorderWidthRight  = 1,
                BorderWidthBottom = 1,
                BorderColor       = new Color(0.3f, 0.2f, 0.1f, 1f),
                ContentMarginLeft  = 4,
                ContentMarginRight = 4,
            };
            _nameInput.AddThemeStyleboxOverride("normal", style);
            _nameInput.AddThemeStyleboxOverride("focus",  style);
        }
    }

    private void OnEgyptianNameToggled(bool toggled)
    {
        if (toggled)
        {
            var rng = new RandomNumberGenerator();
            rng.Randomize();
            _nameInput.Text     = EgyptianNames[rng.RandiRange(0, EgyptianNames.Length - 1)];
            _nameInput.Editable = false;
        }
        else
        {
            _nameInput.Text     = string.Empty;
            _nameInput.Editable = true;
            _nameInput.GrabFocus();
        }
    }

    private void OnContinuePressed()
    {
        var familyName = _nameInput.Text.Trim();
        if (string.IsNullOrEmpty(familyName))
        {
            _nameInput.GrabFocus();
            return;
        }

        // TODO: persist the new family name to game state before starting the game
        GD.Print($"New family: {familyName}");
        GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
    }
}
