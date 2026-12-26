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
		DropList.Dress(mode);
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

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}
}
