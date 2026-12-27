using System;
using System.Threading.Tasks;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Plays a video over everything else, as large as fits in the window without cutting any of it. Any key or click ends it.</summary>
public partial class VideoScreen : CanvasLayer
{
	private readonly TaskCompletionSource _over = new();

	/// <summary>Whether there is one on the screen.</summary>
	public static bool IsOpen { get; private set; }
	public static event Action Changed;

	/// <summary>Ends with the video, or at once if there is none.</summary>
	public static async Task Play(Node from, string name)
	{
		if (Videos.Load(name) is not { } video) return;

		var screen = GD.Load<PackedScene>("res://Ui/video_screen.tscn").Instantiate<VideoScreen>();
		var player = screen.GetNode<VideoStreamPlayer>("%Player");
		player.Stream    = video;
		player.Finished += () => screen._over.TrySetResult();
		from.GetTree().Root.AddChild(screen);
		SoundManager.Instance.PauseMusic(true);
		player.Play();
		await screen._over.Task;
		SoundManager.Instance.PauseMusic(false);
		screen.QueueFree();
	}

	public override void _Ready()
	{
		if (!SettingsManager.Instance.SharpensVideos)
		{
			GetNode<CanvasItem>("%Player").Material = null;
			GetNode<CanvasItem>("%Sharpen").Hide();
		}
		Tell(true);
	}

	public override void _ExitTree() => Tell(false);

	private static void Tell(bool isOpen)
	{
		IsOpen = isOpen;
		Changed?.Invoke();
	}

	public override void _Input(InputEvent @event)
	{
		GetViewport().SetInputAsHandled();
		if (@event is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }) _over.TrySetResult();
	}
}
