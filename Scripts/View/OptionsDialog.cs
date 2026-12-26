using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class OptionsDialog : Control
{
	public override void _Ready()
	{
		var mode = GetNode<OptionButton>("%DisplayMode");
		mode.Selected = (int)GameWindow.Mode;
		mode.ItemSelected += chosen => GameWindow.Mode = (DisplayMode)chosen;
		SetUpList(mode.GetPopup());
		var debanding = GetNode<CheckBox>("%DebandingToggle");
		debanding.ButtonPressed = SettingsManager.Instance.UseDebanding;
		debanding.Toggled += on =>
		{
			SettingsManager.Instance.UseDebanding = on;
			SettingsManager.Instance.SaveSettings();
		};
		var crt = GetNode<CheckBox>("%CrtToggle");
		crt.ButtonPressed = SettingsManager.Instance.UseCrt;
		crt.Toggled += on =>
		{
			SettingsManager.Instance.UseCrt = on;
			SettingsManager.Instance.SaveSettings();
		};
		var color = GetNode<HSlider>("%CrtColor");
		color.Value = SettingsManager.Instance.CrtColor;
		ShowColor();
		color.ValueChanged += value =>
		{
			SettingsManager.Instance.CrtColor = (int)value;
			SettingsManager.Instance.SaveSettings();
			ShowColor();
		};
		GetNode<Button>("%Sound").Pressed += () =>
			AddChild(GD.Load<PackedScene>("res://Ui/sound_options.tscn").Instantiate());
		GetNode<Button>("%Game").Pressed += () =>
			AddChild(GD.Load<PackedScene>("res://Ui/game_settings.tscn").Instantiate());
		GetNode<Button>("%Back").Pressed += QueueFree;

		void ShowColor() => GetNode<Label>("%CrtColorLabel").Text = $"CRT Color {color.Value}%";
	}

	/// <summary>The menus of the theme are those of the top bar, with no border and nothing beside the text.</summary>
	private void SetUpList(PopupMenu list)
	{
		list.AddThemeStyleboxOverride("panel", GetThemeStylebox("panel", "InsetPanel"));
		list.AddThemeFontOverride("font", GetThemeFont("font", "WhiteLabel"));
		list.AddThemeStyleboxOverride("hover", GetThemeStylebox("hover", "RowButton"));
		list.AddThemeConstantOverride("item_end_padding", -26);
		list.AddThemeConstantOverride("v_separation", 4);
		for (int i = 0; i < list.ItemCount; i++) list.SetItemAsRadioCheckable(i, false);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}
}
