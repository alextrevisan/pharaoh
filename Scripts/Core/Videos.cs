using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Videos of the original game. Godot does not read their format, so ffmpeg, if the player has it, turns them into
/// Theora behind the scenes, only once. Those that are not ready are left out.
/// </summary>
public static class Videos
{
	public const string Intro = "Intro", Ending = "win_grand";

	private const string Cache = "user://videos";

	// The first ones that a new family sees come first.
	private static readonly string[] All = ["pre_dynastic", "Archaic", "old_kingdom", "middle_kingdom", "new_king", Ending, Intro];

	private static readonly Lock Gate = new();
	private static Process _ffmpeg;
	private static bool _isStarted, _isClosing;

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
	public static VideoStream Load(string name) => IsReady(name) ? new VideoStreamTheora { File = PathOf(name) } : null;

	public static bool IsReady(string name) => name != null && Godot.FileAccess.FileExists(PathOf(name));

	private static string PathOf(string name) => $"{Cache}/{name}.ogv";

	/// <summary>Converts those that are missing, one at a time and without hurry.</summary>
	public static void Prepare()
	{
		if (_isStarted || DisplayServer.GetName() == "headless") return;
		_isStarted = true;

		string folder = ProjectSettings.GlobalizePath(Cache);
		var pending = All
			.Select(name => (From: GameFolder.Resolve($"BINKS/High/{name}_big.bik"), To: Path.Combine(folder, name + ".ogv")))
			.Where(video => video.From != null && !File.Exists(video.To)).ToArray();
		if (pending.Length == 0) return;

		Directory.CreateDirectory(folder);
		new Thread(() =>
		{
			try
			{
				foreach (var (from, to) in pending)
					if (!Convert(from, to)) return;
			}
			catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
			{
				Console.WriteLine($"The videos need ffmpeg: {e.Message}");
			}
		}) { IsBackground = true }.Start();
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
