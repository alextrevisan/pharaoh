#if TOOLS
using Godot;

namespace Pharaoh.VFS;

/// <summary>Adds the panel of original Pharaoh images to the editor.</summary>
[Tool]
public partial class VFSPlugin : EditorPlugin
{
	private EditorDock _dock;

	public override void _EnterTree()
	{
		_dock = new EditorDock
		{
			Title = "Pharaoh",
			DefaultSlot = EditorDock.DockSlot.Bottom,
			AvailableLayouts = EditorDock.DockLayout.All,
		};
		_dock.AddChild(new VFSBrowser());
		AddDock(_dock);
	}

	public override void _ExitTree()
	{
		RemoveDock(_dock);
		_dock.QueueFree();
	}
}
#endif
