using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Videos of the original game. Godot does not read their format, so ffmpeg, if the player has it, turns them into
/// Theora behind the scenes, only once. Those that are not ready are left out. Those of a copy in the language of the player,
/// with their own narration, come before the ones of the game.
/// </summary>
public static class Videos
{
	public const string Intro = "Intro", Ending = "win_grand";

	private const string Cache = "user://videos", Imported = "user://languages";

	// The first ones that a new family sees come first.
	private static readonly string[] All = ["pre_dynastic", "Archaic", "old_kingdom", "middle_kingdom", "new_king", Ending, Intro];

	private static readonly Lock Gate = new();
	private static readonly Queue<(string From, string Language)> Copies = [];
	private static readonly HashSet<string> Failed = [];
	private static Process _ffmpeg;
	private static bool _isWorking, _isClosing, _canConvert = true;

	/// <summary>The video that opens the campaign, or null.</summary>
	public static string OfCampaign(string key) => key switch
	{
		"PREDYNASTIC_PERIOD" => "pre_dynastic",
		"ARCHAIC_PERIOD"     => "Archaic",
		"OLD_KINGDOM"        => "old_kingdom",
		"MIDDLE_KINGDOM"     => "middle_kingdom",
		"NEW_KINGDOM"        => "new_king",
		_                    => null,
	};

	/// <summary>The video ready to play, or null.</summary>
	public static VideoStream Load(string name) => PathOf(name) is { } path ? new VideoStreamTheora { File = path } : null;

	public static bool IsReady(string name) => PathOf(name) != null;

	private static string PathOf(string name) =>
		name == null ? null : new[] { $"{Cache}/{Language.Current}/{name}.ogv", $"{Cache}/{name}.ogv" }.FirstOrDefault(Godot.FileAccess.FileExists);

	/// <summary>Copies the videos of a game in the current language behind the scenes, and converts them. It may be a folder or the image of a CD.</summary>
	/// <returns>Whether it has any.</returns>
	public static bool Import(string from)
	{
		if (!EditionVideos.AreIn(from, All)) return false;
		lock (Gate) Copies.Enqueue((from, Language.Current));
		Prepare();
		return true;
	}

	/// <summary>Converts those that are missing, one at a time and without hurry.</summary>
	public static void Prepare()
	{
		lock (Gate)
		{
			if (_isWorking || _isClosing) return;
			_isWorking = true;
		}
		if (DisplayServer.GetName() == "headless") _canConvert = false;
		string cache = ProjectSettings.GlobalizePath(Cache), imported = ProjectSettings.GlobalizePath(Imported);
		new Thread(() =>
		{
			while (Work(cache, imported)) { }
		}) { IsBackground = true }.Start();
	}

	/// <summary>Does the next thing, and says whether to go on.</summary>
	private static bool Work(string cache, string imported)
	{
		try
		{
			(string From, string Language) copy;
			bool isCopy;
			lock (Gate) isCopy = Copies.TryDequeue(out copy);
			if (isCopy)
			{
				string folder = Path.Combine(imported, copy.Language);
				Directory.CreateDirectory(folder);
				EditionVideos.Copy(copy.From, All, folder, () => !_isClosing, video => Failed.Remove(video));
			}
			else if (_canConvert && Pending(cache, imported) is { } video)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(video.To)!);
				if (!Convert(video.From, video.To)) Failed.Add(video.From);
				else if (video.IsCopy) File.Delete(video.From);
			}
			else
				lock (Gate) return _isWorking = Copies.Count > 0;
		}
		catch (Win32Exception e)
		{
			Console.WriteLine($"The videos need ffmpeg: {e.Message}");
			_canConvert = false;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			Console.WriteLine($"The videos are not ready: {e.Message}");
			lock (Gate) return _isWorking = Copies.Count > 0;
		}
		lock (Gate) return _isWorking = !_isClosing;
	}

	/// <summary>The next video to convert, or null. Those of a language are copies that are deleted afterwards.</summary>
	private static (string From, string To, bool IsCopy)? Pending(string cache, string imported)
	{
		var languages = Directory.Exists(imported) ? Directory.GetDirectories(imported) : [];
		var copies    = languages.SelectMany(folder => All.Select(name =>
			(From: Path.Combine(folder, name + ".bik"), To: Path.Combine(cache, Path.GetFileName(folder), name + ".ogv"), IsCopy: true)));
		var ours      = All.Select(name => (From: GameFolder.Resolve($"BINKS/High/{name}_big.bik"), To: Path.Combine(cache, name + ".ogv"), IsCopy: false));
		return copies.Where(video => File.Exists(video.From)).Concat(ours.Where(video => video.From != null && !File.Exists(video.To)))
			.Where(video => !Failed.Contains(video.From)).Select(video => ((string, string, bool)?)video).FirstOrDefault();
	}

	private static bool Convert(string from, string to)
	{
		string unfinished = to + ".part";
		var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, CreateNoWindow = true };
		foreach (string argument in new[]
		         {
			         "-nostdin", "-v", "error", "-y", "-i", from, "-c:v", "libtheora", "-q:v", "8", "-c:a", "libvorbis", "-q:a", "5",
			         "-threads", "1", "-f", "ogg", unfinished,
		         })
			start.ArgumentList.Add(argument);

		lock (Gate)
		{
			if (_isClosing) return false;
			_ffmpeg = Process.Start(start)!;
		}
		_ffmpeg.WaitForExit();
		lock (Gate)
		{
			bool isDone = _ffmpeg.ExitCode == 0 && !_isClosing;
			_ffmpeg.Dispose();
			_ffmpeg = null;
			if (isDone) File.Move(unfinished, to, overwrite: true);
			else File.Delete(unfinished);
			return isDone;
		}
	}

	/// <summary>The game is closing.</summary>
	public static void Stop()
	{
		lock (Gate)
		{
			_isClosing = true;
			if (_ffmpeg is { HasExited: false }) _ffmpeg.Kill();
		}
	}
}
