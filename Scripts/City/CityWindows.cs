using System;
using System.Linq;
using Godot;

namespace pharaoh.Scripts.City;

/// <summary>The windows over the city. Each one opens on top of those that are already there.</summary>
/// <param name="place">The node that has them all, and nothing else.</param>
internal sealed class CityWindows(Control place)
{
	// Godot forgets a window that nobody has, and would load it again each time it opens.
	private readonly PackedScene[] _kept = new[] { "message_window", "confirm_dialog", "info_panel", "overseers" }.Select(Load).ToArray();

	/// <summary>Where the windows that open themselves go, such as the messages and the questions.</summary>
	public Control Place => place;

	public bool IsOpen => place.GetChildCount() > 0;

	/// <summary>Opens a window by the name of its scene.</summary>
	/// <param name="before">What the window needs before it is ready. The rest may be done with what this returns.</param>
	public T Open<T>(string scene, Action<T> before = null) where T : Control
	{
		var window = Load(scene).Instantiate<T>();
		before?.Invoke(window);
		place.AddChild(window);
		return window;
	}

	/// <summary>Opens the help at a topic, by its number.</summary>
	public void OpenHelp(int topic) => MessageWindow.Open(place, topic);

	public void CloseAll()
	{
		foreach (var window in place.GetChildren()) window.QueueFree();
	}

	private static PackedScene Load(string scene) => GD.Load<PackedScene>($"res://Ui/{scene}.tscn");
}
