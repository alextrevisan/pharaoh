using System.Collections.Generic;
using System.Linq;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>What each key does. The player clicks on one, and presses the key that it should have. Nothing changes until OK.</summary>
public partial class ShortcutsDialog : Control
{
	private const int TextSection = 45;
	private const string Waiting = "Press a key...", None = "-";

	/// <summary>One line: a name and a button with the key.</summary>
	[Export] public PackedScene Row { get; set; }

	private readonly Dictionary<string, Button> _buttons = [];
	private Dictionary<string, string> _chosen;
	private KeyAction _waiting; // for its key

	public override void _Ready()
	{
		_chosen = new Dictionary<string, string>(SettingsManager.Instance.Keys);
		var list = GetNode("%List");
		foreach (var group in Shortcuts.All.GroupBy(shortcut => shortcut.Group))
		{
			list.AddChild(new Label { Text = group.Key, ThemeTypeVariation = "YellowLabel" });
			foreach (var shortcut in group)
			{
				var row    = Row.Instantiate<Control>();
				var button = row.GetNode<Button>("Key");
				row.GetNode<Label>("Name").Text = shortcut.Name.Trim();
				button.Pressed += () => WaitFor(shortcut);
				_buttons[shortcut.Id] = button;
				list.AddChild(row);
			}
		}
		ShowKeys();
		GetNode<Button>("%Ok").Text     = GameText.Get(TextSection, 4, "OK");
		GetNode<Button>("%Cancel").Text = GameText.Get(TextSection, 1, "Cancel");
		GetNode<Button>("%Cancel").Pressed   += QueueFree;
		GetNode<Button>("%Defaults").Pressed += () =>
		{
			_chosen.Clear();
			WaitFor(null);
		};
		GetNode<Button>("%Ok").Pressed += () =>
		{
			SettingsManager.Instance.Keys = _chosen;
			SettingsManager.Instance.SaveSettings();
			QueueFree();
		};
	}

	private void WaitFor(KeyAction shortcut)
	{
		_waiting = shortcut;
		ShowKeys();
	}

	private void ShowKeys()
	{
		foreach (var shortcut in Shortcuts.All)
		{
			var keys = Shortcuts.KeysOf(shortcut, _chosen);
			_buttons[shortcut.Id].Text = shortcut == _waiting ? Waiting : keys.Count == 0 ? None : Shortcuts.NameOf(keys[0]);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
			GetViewport().SetInputAsHandled();
			if (_waiting == null) QueueFree();
			else WaitFor(null);
		}
		if (_waiting == null || @event is not InputEventKey { Pressed: true, Echo: false } pressed) return;
		GetViewport().SetInputAsHandled();
		if (pressed.Keycode is Key.Ctrl or Key.Shift or Key.Alt or Key.Meta or Key.None) return; // another one comes with it
		if (pressed.Keycode is Key.Delete or Key.Backspace) _chosen[_waiting.Id] = string.Empty;
		else if (pressed.Keycode != Key.Escape) Give(Shortcuts.KeyOf(pressed));
		WaitFor(null);
	}

	/// <summary>A key does a single thing: what had it before is left without any.</summary>
	private void Give(Key key)
	{
		foreach (var other in Shortcuts.All.Where(each => each != _waiting && Shortcuts.KeysOf(each, _chosen).Contains(key)).ToArray()) _chosen[other.Id] = string.Empty;
		_chosen[_waiting.Id] = Shortcuts.NameOf(key);
	}
}
