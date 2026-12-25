using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Covers the window while a city loads behind the scenes. Nothing under it gets the mouse or the keys.</summary>
public partial class LoadingScreen : CanvasLayer
{
	private const int Files = 43; // text section

	private Node _paused;

	/// <summary>Shows it over the scene, which waits until it closes.</summary>
	public static LoadingScreen Open(Node over, bool isSave)
	{
		var screen = GD.Load<PackedScene>("res://Ui/loading_screen.tscn").Instantiate<LoadingScreen>();
		screen.GetNode<Label>("%Text").Text = isSave ? GameText.Get(Files, 1, "Loading saved game") : GameText.Get(Files, 4, "Loading a mission");
		var tree = over.GetTree();
		screen._paused = tree.CurrentScene;
		screen._paused.ProcessMode = ProcessModeEnum.Disabled;
		tree.Root.AddChild(screen);
		return screen;
	}

	/// <summary>Takes it away and lets the scene under it go on, if it is still there.</summary>
	public void Close()
	{
		if (IsInstanceValid(_paused)) _paused.ProcessMode = ProcessModeEnum.Inherit;
		QueueFree();
	}

	public override void _Input(InputEvent @event) => GetViewport().SetInputAsHandled();
}
