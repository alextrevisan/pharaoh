using System.IO;
using System.Text;
using System.Threading;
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
				UserFolder.Prepare();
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
		ReadAhead();
		return true;
	}

	/// <summary>Real path of an install file (e.g. "Data/Empire.sg3"), or null.</summary>
	public static string Resolve(string relativePath) =>
		Root == null ? null : GameInstall.Resolve(Root, relativePath);

	/// <summary>Contents of an install text file (Latin-1), or empty if it does not exist.</summary>
	public static string ReadText(string relativePath) =>
		Resolve(relativePath) is { } path ? File.ReadAllText(path, Encoding.Latin1) : string.Empty;

	private static readonly CancellationTokenSource Closing = new();
	private static bool _isReadingAhead;

	/// <summary>Gets the files into memory behind the scenes, so that the game does not wait for a slow disk later.</summary>
	public static void ReadAhead()
	{
		if (_isReadingAhead || Root is not { } root || DisplayServer.GetName() == "headless") return;
		_isReadingAhead = true;
		new Thread(() => Pharaoh.Core.GameData.ReadAhead.Run(root, Closing.Token))
			{ IsBackground = true, Priority = ThreadPriority.Lowest }.Start();
	}

	/// <summary>The game is closing.</summary>
	public static void StopReading() => Closing.Cancel();
}
