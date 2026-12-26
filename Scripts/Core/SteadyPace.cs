using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Keeps the game going at its pace behind other windows. Some desktops give almost no frames to a window that is covered,
/// and whoever waits for them, as vertical sync does, stops with them. Without the focus the game counts its own frames.
/// </summary>
public partial class SteadyPace : Node
{
	private const int UsualRate = 60;

	private DisplayServer.VSyncMode _sync;
	private int _cap;
	private bool _isAway;

	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusOut && !_isAway)
		{
			(_isAway, _sync, _cap) = (true, DisplayServer.WindowGetVsyncMode(), Engine.MaxFps);
			float rate = DisplayServer.ScreenGetRefreshRate();
			Engine.MaxFps = _cap > 0 ? _cap : rate > 0 ? Mathf.RoundToInt(rate) : UsualRate;
			// Not every system has both.
			DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Mailbox);
			if (DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Mailbox) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
		}
		else if (what == NotificationApplicationFocusIn && _isAway)
		{
			_isAway       = false;
			Engine.MaxFps = _cap;
			DisplayServer.WindowSetVsyncMode(_sync);
		}
	}
}
