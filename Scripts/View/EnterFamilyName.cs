using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class EnterFamilyName : Control
{
    private const int BackgroundIndex = 291;

    private static readonly PackedScene NamePickerScene = GD.Load<PackedScene>("res://Ui/egyptian_name_picker.tscn");

    public static string CurrentFamilyName = string.Empty;

    private LineEdit _nameInput;

    private bool EgyptianNamePickerIsOpen = false;

    public override void _Ready()
    {
        var background = GetNodeOrNull<TextureRect>("%Background");
        _nameInput     = GetNodeOrNull<LineEdit>("%FamilyNameInput");
        _nameInput.Text = CurrentFamilyName;

        var bgTexture = SGImageLoader.LoadImage(PharaohFiles.Unloaded, BackgroundIndex);
        if (bgTexture != null)
        {
            background.Texture       = bgTexture;
            background.ExpandMode    = TextureRect.ExpandModeEnum.IgnoreSize;
            background.StretchMode   = TextureRect.StretchModeEnum.KeepAspectCovered;
            background.TextureFilter = TextureFilterEnum.Linear;
        }

        ApplyStyles();

        GetNode<Button>("%ChooseEgyptianName").Pressed         += OnChooseEgyptianNamePressed;
        GetNode<TextureButton>("%ContinueButton").Pressed      += OnContinuePressed;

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
            var texNormal  = SGImageLoader.LoadImage(PharaohFiles.General, 326);
            var texPressed = SGImageLoader.LoadImage(PharaohFiles.General, 327);

            if (texNormal  != null) continueBtn.TextureNormal  = texNormal;
            if (texPressed != null)
            {
                continueBtn.TexturePressed = texPressed;
                continueBtn.TextureHover   = texPressed;
            }
        }
    }

    private void OnChooseEgyptianNamePressed()
    {
        var picker = NamePickerScene.Instantiate<EgyptianNamePicker>();
        picker.Connect("NameSelected",
            Callable.From<string>(name => {
                _nameInput.Text = name;
            }));
        EgyptianNamePickerIsOpen = true;
        AddChild(picker);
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

    public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
            if (EgyptianNamePickerIsOpen)
            {
                EgyptianNamePickerIsOpen = false;
                return;
            }
			GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
		}
	}
}
