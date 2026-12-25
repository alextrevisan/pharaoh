using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What a god can do for the city. Any click closes it.</summary>
public partial class GodInfo : Control
{
	private const int Texts = 59, FirstGod = 32;

	public void Show(int god)
	{
		GetNode<Label>("%Text").Text     = GameText.Get(Texts, FirstGod + god, string.Empty);
		GetNode<Label>("%Continue").Text = GameText.Get(13, 1, "Right-click to continue");
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
