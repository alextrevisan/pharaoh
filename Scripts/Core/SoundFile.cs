using Godot;
using Pharaoh.Core.Vfs;

namespace pharaoh.Scripts.Core;

/// <summary>Original sounds (.wav and .mp3), by path in the game folder or by vfs:// + that path.</summary>
public static class SoundFile
{
	public static bool IsWav(string path) => path.GetExtension().ToLowerInvariant() == "wav";
	private static bool IsMp3(string path) => path.GetExtension().ToLowerInvariant() == "mp3";

	public static bool IsSoundPath(string path) => IsWav(path) || IsMp3(path);

	/// <summary>The sound, or null if the file does not exist.</summary>
	public static AudioStream Load(string path)
	{
		if (GameFolder.Resolve(path.TrimPrefix(VfsPath.Scheme)) is not { } file) return null;
		return IsWav(path) ? AudioStreamWav.LoadFromFile(file) : AudioStreamMP3.LoadFromFile(file);
	}
}
