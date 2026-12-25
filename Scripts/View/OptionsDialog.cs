using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class OptionsDialog : Control
{
	public override void _Ready()
	{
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
		GetNode<Button>("%Sound").Pressed += () =>
			AddChild(GD.Load<PackedScene>("res://Ui/sound_options.tscn").Instantiate());
		GetNode<Button>("%Back").Pressed += QueueFree;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}
}
