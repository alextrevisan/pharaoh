using System;
using System.IO;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>The folder of the player's saves and settings, user:// in Godot.</summary>
public static class UserFolder
{
	private static readonly Lazy<bool> Brought = new(Bring);

	/// <summary>To be called before anything is read from the folder or written there.</summary>
	public static void Prepare() => _ = Brought.Value;

	// The first versions left it where Godot puts the data of a project without a folder of its own.
	private static bool Bring()
	{
		string godot = OperatingSystem.IsLinux() ? "godot" : "Godot";
		try
		{
			return OldUserFolder.Bring(Path.Combine(OS.GetDataDir(), godot, "app_userdata", "pharaoh"), OS.GetUserDataDir());
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			GD.PushWarning($"The saves of the previous version stay in their old folder: {e.Message}");
			return false;
		}
	}
}
