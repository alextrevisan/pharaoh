using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.Core.Theme;

/// <summary>
/// ThemeManager autoload that creates and applies a global Theme resource.
/// Sets up default styles for UI components like Panel, Label, Button, etc.
/// </summary>
public partial class ThemeManager : Node
{
	public static ThemeManager Instance { get; private set; }

	public override void _Ready()
	{
		Instance = this;

		var theme = new Godot.Theme();

		// Setup Panel style
		SetupPanelTheme(theme);

		// Setup Button styles
		SetupButtonTheme(theme);

		// Setup Label fonts
		SetupLabelTheme(theme);

		// Apply theme to root
		GetTree().Root.Theme = theme;
	}

	private void SetupPanelTheme(Godot.Theme theme)
	{
		var panelStyle = PanelStyleBuilder.Build();
		theme.SetStylebox("panel", "Panel", panelStyle);
	}

	private void SetupButtonTheme(Godot.Theme theme)
	{
		var (normal, pressed, hover) = ButtonStyleBuilder.Build();

		theme.SetStylebox("normal", "Button", normal);
		theme.SetStylebox("pressed", "Button", pressed);
		theme.SetStylebox("hover", "Button", hover);

		var buttonFont = FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight);
		if (buttonFont != null)
		{
			theme.SetFont("font", "Button", buttonFont);
		}
	}

	private void SetupLabelTheme(Godot.Theme theme)
	{
		var font = FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnLight);
		if (font != null)
		{
			theme.SetFont("font", "Label", font);
		}
	}
}
