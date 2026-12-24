using System;
using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>
/// When the game closes, releases C# objects no longer in use (such as the vfs:// textures of previous
/// screens) while Godot still exists. If .NET released them later, the game would crash on exit.
/// </summary>
public partial class CleanExit : Node
{
	public override void _ExitTree()
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
	}
}
