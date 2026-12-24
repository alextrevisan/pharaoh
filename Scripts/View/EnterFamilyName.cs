using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;
using Pharaoh.Scripts.Core;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.View;

public partial class EnterFamilyName : Control
{
    private static readonly PackedScene NamePickerScene = GD.Load<PackedScene>("res://Ui/egyptian_name_picker.tscn");

    public static string CurrentFamilyName = string.Empty;

    private LineEdit _nameInput;

    private EgyptianNamePicker _picker;

    public override void _Ready()
    {
        _nameInput     = GetNodeOrNull<LineEdit>("%FamilyNameInput");
        _nameInput.Text = CurrentFamilyName;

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
        _picker = NamePickerScene.Instantiate<EgyptianNamePicker>();
        _picker.Connect("NameSelected",
            Callable.From<string>(name => {
                _nameInput.Text = name;
            }));
        AddChild(_picker);
    }

    private void OnContinuePressed()
    {
        var familyName = _nameInput.Text.Trim();
        if (!FamilyName.IsValid(familyName))
        {
            _nameInput.GrabFocus();
            return;
        }

        if (!SaveManager.Instance.AddFamily(familyName))
        {
            GetNode<Label>("%Title").Text = "This name is already being used.  Choose another name.";
            _nameInput.GrabFocus();
            return;
        }

        FamilyHome.FamilyName = familyName;
        GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
    }

    public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
            if (IsInstanceValid(_picker))
            {
                return;
            }
			GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
		}
	}
}
