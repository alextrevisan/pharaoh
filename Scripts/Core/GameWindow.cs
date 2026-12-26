using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>How the game takes the screen. The numbers go to the settings.</summary>
public enum DisplayMode { Windowed, FullScreen, ExclusiveFullScreen }

/// <summary>What the window was like when the game closed. The size and the place are those it has when it is neither maximized nor in full screen.</summary>
public record WindowState
{
	public DisplayMode Mode { get; set; }
	/// <summary>The one that the key for the full screen goes to.</summary>
	public DisplayMode LastFullScreen { get; set; } = DisplayMode.FullScreen;
	public bool IsMaximized { get; set; }
	public int Screen { get; set; }
	public int Width { get; set; }
	public int Height { get; set; }
	public int X { get; set; }
	public int Y { get; set; }
}

/// <summary>Opens the window as it was the last time, and remembers how the player leaves it.</summary>
public partial class GameWindow : Node
{
	// Nothing tells that a window was moved, and while it changes its mode the size may still be that of the other.
	private const double Pause = 0.5;

	private static bool CanChange => DisplayServer.GetName() != "headless" && !Engine.IsEmbeddedInEditor();

	private WindowState _seen;

	public static DisplayMode Mode
	{
		get => SettingsManager.Instance.Window.Mode;
		set
		{
			var settings = SettingsManager.Instance;
			settings.Window = settings.Window with { Mode = value, LastFullScreen = value == DisplayMode.Windowed ? settings.Window.LastFullScreen : value };
			settings.SaveSettings();
			Apply(settings.GetWindow(), settings.Window);
		}
	}

	/// <summary>From the window to the full screen that was last in use, or back.</summary>
	public static void Toggle() => Mode = Mode == DisplayMode.Windowed ? SettingsManager.Instance.Window.LastFullScreen : DisplayMode.Windowed;

	public override void _Ready()
	{
		if (!CanChange) return;
		Restore();
		var clock = new Timer { WaitTime = Pause, Autostart = true, ProcessMode = ProcessModeEnum.Always };
		clock.Timeout += Look;
		AddChild(clock);
	}

	public override void _Notification(int what)
	{
		if (what == NotificationWMCloseRequest && CanChange) Keep(StateNow());
	}

	private void Restore()
	{
		var window = GetWindow();
		var state  = SettingsManager.Instance.Window;
		var usual  = new Vector2I(ProjectSettings.GetSetting("display/window/size/window_width_override").AsInt32(), ProjectSettings.GetSetting("display/window/size/window_height_override").AsInt32());
		// Any other size was asked for when the game was opened.
		if (window.Size != usual) return;
		if (state.Width > 0 && state.Height > 0)
		{
			var size  = new Vector2I(state.Width, state.Height).Max(window.MinSize);
			var place = new Rect2I(state.X, state.Y, size);
			window.Size = size;
			// The screen where it was may not be there now.
			for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
				if (DisplayServer.ScreenGetUsableRect(i).HasPoint(place.Position + new Vector2I(size.X / 2, 0)))
				{
					window.Position = place.Position;
					break;
				}
		}
		Apply(window, state);
	}

	private static void Apply(Window window, WindowState state)
	{
		if (!CanChange) return;
		if (state.Mode != DisplayMode.Windowed && window.Mode is Window.ModeEnum.Windowed && state.Screen < DisplayServer.GetScreenCount() && state.Screen != window.CurrentScreen)
			window.CurrentScreen = state.Screen;
		var mode = state.Mode switch
		{
			DisplayMode.FullScreen          => Window.ModeEnum.Fullscreen,
			DisplayMode.ExclusiveFullScreen => Window.ModeEnum.ExclusiveFullscreen,
			_                               => state.IsMaximized ? Window.ModeEnum.Maximized : Window.ModeEnum.Windowed,
		};
		if (window.Mode != mode) window.Mode = mode;
	}

	private void Look()
	{
		var now = StateNow();
		if (now == _seen) Keep(now); // it is not changing
		_seen = now;
	}

	private void Keep(WindowState state)
	{
		var settings = SettingsManager.Instance;
		if (state == null || state == settings.Window) return;
		settings.Window = state;
		settings.WriteFile();
	}

	/// <summary>What is known of the window, with what changed. Null while it is minimized.</summary>
	private WindowState StateNow()
	{
		var window = GetWindow();
		var known  = SettingsManager.Instance.Window with { Screen = window.CurrentScreen };
		return window.Mode switch
		{
			Window.ModeEnum.Minimized           => null,
			// Some systems have only one kind of full screen, whichever was asked for.
			Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen when known.Mode != DisplayMode.Windowed => known,
			Window.ModeEnum.Fullscreen          => known with { Mode = DisplayMode.FullScreen, LastFullScreen = DisplayMode.FullScreen },
			Window.ModeEnum.ExclusiveFullscreen => known with { Mode = DisplayMode.ExclusiveFullScreen, LastFullScreen = DisplayMode.ExclusiveFullScreen },
			Window.ModeEnum.Maximized           => known with { Mode = DisplayMode.Windowed, IsMaximized = true },
			_ => known with { Mode = DisplayMode.Windowed, IsMaximized = false, Width = window.Size.X, Height = window.Size.Y, X = window.Position.X, Y = window.Position.Y },
		};
	}
}
