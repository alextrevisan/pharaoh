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
		Apply();
	}

	/// <summary>Builds the theme from the game folder. With no folder chosen, keeps the default theme.</summary>
	public void Apply()
	{
		if (GameFolder.Root == null) return;

		var theme = new Godot.Theme();

		// Setup Panel style
		SetupPanelTheme(theme);

		// Setup Button styles
		SetupButtonTheme(theme);

		// Setup Label fonts
		SetupLabelTheme(theme);

		// Setup LineEdit style
		SetupLineEditTheme(theme);

		// Setup ScrollBar style
		SetupScrollBarTheme(theme);

		// Apply theme to root
		GetTree().Root.Theme = theme;
	}

	private void SetupScrollBarTheme(Godot.Theme theme)
	{
		VScrollBarStyleBuilder.Apply(theme);
		HScrollBarStyleBuilder.Apply(theme);
	}

	private void SetupPanelTheme(Godot.Theme theme)
	{
		theme.SetStylebox("panel", "Panel", PanelStyleBuilder.Build());
		SetupItemListTheme(theme);
	}

	private void SetupItemListTheme(Godot.Theme theme)
	{
		theme.SetStylebox("panel", "ItemList", ListBoxStyleBuilder.Build());

		// Use the light font; modulate color to distinguish selected vs normal
		var font = FontManager.Instance.GetFont(FontManager.FontType.NormalWhiteOnDark);
		if (font != null)
			theme.SetFont("font", "ItemList", font);

		// Selected item: full brightness; unselected: darker
		theme.SetColor("font_selected_color", "ItemList", new Color(1f, 1f, 1f, 1f));
		theme.SetColor("font_color",          "ItemList", new Color(0.25f, 0.25f, 0.25f, 1f));

		// Remove selection highlight, cursor, and separators — only font colour changes
		var empty = new StyleBoxEmpty();
		theme.SetStylebox("selected",                "ItemList", empty);
		theme.SetStylebox("selected_focus",          "ItemList", empty);
		theme.SetStylebox("hovered",                 "ItemList", empty);
		theme.SetStylebox("hovered_selected",        "ItemList", empty);
		theme.SetStylebox("hovered_selected_focus",  "ItemList", empty);
		theme.SetStylebox("cursor",                  "ItemList", empty);
		theme.SetStylebox("cursor_unfocused",        "ItemList", empty);

		// Transparent separator line and zero spacing between items
		theme.SetColor("guide_color", "ItemList", new Color(0, 0, 0, 0));
		theme.SetConstant("v_separation", "ItemList", 0);
	}

	private void SetupButtonTheme(Godot.Theme theme)
	{
		var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();

		theme.SetStylebox("normal", "Button", normal);
		theme.SetStylebox("pressed", "Button", pressed);
		theme.SetStylebox("hover", "Button", hover);
		theme.SetStylebox("disabled", "Button", normal);

		var buttonFont = FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight);
		if (buttonFont != null)
		{
			theme.SetFont("font", "Button", buttonFont);
		}
	}

	private void SetupLabelTheme(Godot.Theme theme)
	{
		var font = FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnLight);
		if (font != null)
		{
			theme.SetFont("font", "Label", font);
		}
	}

	private static void SetupLineEditTheme(Godot.Theme theme)
	{
		var style = LineEditStyleBuilder.Build();
		theme.SetStylebox("normal",    "LineEdit", style);
		theme.SetStylebox("focus",     "LineEdit", style);
		theme.SetStylebox("read_only", "LineEdit", style);

		var font = FontManager.Instance.GetFont(FontManager.FontType.NormalWhiteOnDark);
		if (font != null)
			theme.SetFont("font", "LineEdit", font);
	}
}
