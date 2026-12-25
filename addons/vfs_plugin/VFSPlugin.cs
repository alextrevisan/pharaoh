#if TOOLS
using Godot;
using pharaoh.Scripts.Core;

namespace Pharaoh.VFS;

/// <summary>Adds the panel of original Pharaoh images to the editor.</summary>
[Tool]
public partial class VFSPlugin : EditorPlugin
{
	// Of the project in the editor. It comes from the game, so it is not kept with the source.
	private const string IconPath = "res://icon.png";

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
		MakeIcon();
	}

	private static void MakeIcon()
	{
		if (FileAccess.FileExists(IconPath) || GameIcon.Read() is not { } image) return;
		var files = EditorInterface.Singleton.GetResourceFilesystem();
		if (image.SavePng(IconPath) == Error.Ok && !files.IsScanning()) files.Scan();
	}

	public override void _ExitTree()
	{
		RemoveDock(_dock);
		_dock.QueueFree();
	}
}
#endif
