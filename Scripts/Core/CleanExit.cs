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
		GameFolder.StopReading();
		Videos.Stop();
		Errands.Finish();
		Release();
	}

	/// <summary>
	/// Releases them now. Also needed before loading a scene that shares textures with the previous ones: Godot would
	/// take from its cache one that .NET is about to release.
	/// </summary>
	public static void Release()
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
	}
}
