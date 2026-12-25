using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Choices about how the game is played, which the original does not have. Cancel changes nothing.</summary>
public partial class GameSettings : Control
{
	private const int TextSection = 45;

	public override void _Ready()
	{
		var settings      = SettingsManager.Instance;
		var waterCarriers = GetNode<CheckBox>("%WaterCarriers");
		waterCarriers.ButtonPressed = settings.ForcedWaterCarriers;

		GetNode<Button>("%Ok").Text     = GameText.Get(TextSection, 4, "OK");
		GetNode<Button>("%Cancel").Text = GameText.Get(TextSection, 1, "Cancel");
		GetNode<Button>("%Ok").Pressed += () =>
		{
			settings.ForcedWaterCarriers = waterCarriers.ButtonPressed;
			settings.SaveSettings();
			QueueFree();
		};
		GetNode<Button>("%Cancel").Pressed += QueueFree;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
