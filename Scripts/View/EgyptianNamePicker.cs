using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.View;

/// <summary>
/// Overlay dialog showing two columns of Egyptian names (Male / Female).
/// Labels highlight blue on hover and yellow when selected.
/// Emits NameSelected when the player confirms a choice.
/// </summary>
public partial class EgyptianNamePicker : Control
{
    [Signal] public delegate void NameSelectedEventHandler(string name);

    private static readonly string[] MaleNames =
    [
        "Akunosh", "Behermerut", "Genubath", "Hemaka", "Iharus",
        "Khensthoth", "Mentuemhat", "Minnakht", "Nebhotep", "Nefermenu",
        "Neshi", "Nimlot", "Osorkon", "Pashedu", "Prahshepses",
        "Senhedjem", "Tahrqa", "Wepawermose", "Yanhamu", "Zazamoukh",
    ];

    private static readonly string[] FemaleNames =
    [
        "Abana", "Baktwerel", "Duathor", "Enehy", "Herneith",
        "Hetephenebti", "Iras", "Isetemkheb", "Khamaat", "Kiya",
        "Meretseger", "Mutnodjmet", "Neferura", "Nefertiri", "Peshet",
        "Reddjedet", "Sutailja", "Tetisheri", "Ubastet", "Wepwawet",
    ];

    private Label _selectedLabel;
    private string _selectedName = "";

    public override void _Ready()
    {
        var maleContainer   = GetNode<VBoxContainer>("%MaleNames");
        var femaleContainer = GetNode<VBoxContainer>("%FemaleNames");

        foreach (var name in MaleNames)   AddNameLabel(maleContainer,   name);
        foreach (var name in FemaleNames) AddNameLabel(femaleContainer,  name);

        ApplyStyles();

        GetNode<Button>("%Ok").Pressed += OnOkPressed;
    }

    private void AddNameLabel(VBoxContainer container, string name)
    {
        var label = new Label
        {
            Text               = name,
            MouseFilter        = MouseFilterEnum.Stop,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };

        label.MouseEntered += () => OnLabelHover(label, entering: true);
        label.MouseExited  += () => OnLabelHover(label, entering: false);
        label.GuiInput     += evt => OnLabelInput(label, name, evt);

        container.AddChild(label);
    }

    private void OnLabelHover(Label label, bool entering)
    {
        var font = FontManager.Instance.GetFont(
            entering 
            ? FontManager.FontType.NormalBlue 
            : label == _selectedLabel 
                ?  FontManager.FontType.NormalYellow
                : FontManager.FontType.NormalBlackOnLight);
        label.AddThemeFontOverride("font", font);
    }

    private void OnLabelInput(Label label, string name, InputEvent evt)
    {
        if (evt is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            return;

        // Deselect previous
        _selectedLabel?.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight));

        _selectedLabel = label;
        _selectedName  = name;
        EmitSignal(SignalName.NameSelected, _selectedName);
        OnLabelHover(label, false);
    }

    private void ApplyStyles()
    {
        var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();
        var ok = GetNodeOrNull<Button>("%Ok");
        if (ok != null)
        {
            ok.AddThemeStyleboxOverride("normal",  normal);
            ok.AddThemeStyleboxOverride("pressed", pressed);
            ok.AddThemeStyleboxOverride("hover",   hover);
        }
    }

    private void OnOkPressed()
    {
        if (!string.IsNullOrEmpty(_selectedName))
            EmitSignal(SignalName.NameSelected, _selectedName);
        QueueFree();
    }

    public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
			QueueFree();
		}
	}
}
