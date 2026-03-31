using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.View;

public partial class OptionsDialog : Control
{
	private CheckBox _debandingToggle;
	private Button _backButton;

	public override void _Ready()
	{
		var titleLabel = GetNodeOrNull<Label>("%Title");
		if (titleLabel != null)
		{
			var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
			if (font != null) titleLabel.AddThemeFontOverride("font", font);
		}

		_debandingToggle = GetNode<CheckBox>("%DebandingToggle");
		_backButton = GetNode<Button>("%Back");

		// Load current state
		_debandingToggle.ButtonPressed = SettingsManager.Instance.UseDebanding;

		// Apply theme to back button
		var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();
		_backButton.AddThemeStyleboxOverride("normal", normal);
		_backButton.AddThemeStyleboxOverride("pressed", pressed);
		_backButton.AddThemeStyleboxOverride("hover", hover);

		_debandingToggle.Toggled += OnDebandingToggled;
		_backButton.Pressed += OnBackPressed;
	}

	private void OnDebandingToggled(bool toggledOn)
	{
		SettingsManager.Instance.UseDebanding = toggledOn;
		SettingsManager.Instance.SaveSettings();
	}

	private void OnBackPressed()
	{
		QueueFree();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			OnBackPressed();
	}
}
