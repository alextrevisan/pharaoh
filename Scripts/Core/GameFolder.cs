using System.IO;
using System.Text;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Pharaoh install folder chosen by the player. Every original file is opened through here.
/// It is static, not an autoload, because the editor also uses it to load vfs:// paths.
/// </summary>
public static class GameFolder
{
	private const string SettingPath = "user://game_folder.txt";

	private static bool _loaded;
	private static string _root;

	/// <summary>Install root, or null if not chosen yet or no longer valid.</summary>
	public static string Root
	{
		get
		{
			if (!_loaded)
			{
				_loaded = true;
				string path = ProjectSettings.GlobalizePath(SettingPath);
				_root = File.Exists(path) ? GameInstall.FindRoot(File.ReadAllText(path).Trim()) : null;
			}
			return _root;
		}
	}

	/// <summary>Validates and stores the chosen folder. Returns false, changing nothing, if it is invalid.</summary>
	public static bool TrySet(string directory)
	{
		string root = GameInstall.FindRoot(directory);
		if (root == null) return false;

		File.WriteAllText(ProjectSettings.GlobalizePath(SettingPath), root);
		_root = root;
		_loaded = true;
		return true;
	}

	/// <summary>Real path of an install file (e.g. "Data/Empire.sg3"), or null.</summary>
	public static string Resolve(string relativePath) =>
		Root == null ? null : GameInstall.Resolve(Root, relativePath);

	/// <summary>Contents of an install text file (Latin-1), or empty if it does not exist.</summary>
	public static string ReadText(string relativePath) =>
		Resolve(relativePath) is { } path ? File.ReadAllText(path, Encoding.Latin1) : string.Empty;
}
