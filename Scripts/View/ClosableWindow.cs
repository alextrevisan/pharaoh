using Godot;

namespace pharaoh.Scripts.View;

/// <summary>A window that the right button closes.</summary>
public abstract partial class ClosableWindow : Control
{
	/// <summary>The click does not reach the screen below.</summary>
	protected virtual bool KeepsClick => true;

	protected virtual void OnRightClick() => QueueFree();

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		if (KeepsClick) GetViewport().SetInputAsHandled();
		OnRightClick();
	}
}
