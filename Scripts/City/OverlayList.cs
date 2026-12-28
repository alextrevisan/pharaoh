using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The menu of overlays. The mouse over a line with overlays of its own opens them beside it, at the same height.</summary>
public partial class OverlayList : Control
{
	/// <summary>One line: a plaque with the name.</summary>
	[Export] public PackedScene Item { get; set; }

	/// <summary>An overlay was chosen.</summary>
	public event Action<Overlay> Picked;

	private Control _nested, _items;
	private Timer _leaving; // the mouse may cross the gap between the lists

	public override void _Ready()
	{
		_nested  = GetNode<Control>("%Nested");
		_items   = GetNode<Control>("%Items");
		_leaving = GetNode<Timer>("%Leaving");
		_leaving.Timeout += _nested.Hide;

		foreach (var (name, overlays) in OverlayMenu.Entries.Append(OverlayMenu.Others))
		{
			var line = Add(GetNode<Control>("%Main"), name);
			if (overlays.Count == 0)
			{
				line.MouseEntered += _nested.Hide;
				line.Pressed      += () => Pick((Overlay)name);
			}
			else
			{
				line.MouseEntered += () => Open(line, overlays);
				line.Pressed      += () => Open(line, overlays);
			}
		}
		var others = GetNode<Control>("%Main").GetChild<Control>(-1);
		others.Hide();
		VisibilityChanged += () =>
		{
			_nested.Hide();
			others.Visible = SettingsManager.Instance.ShowsMoreOverlays;
		};
	}

	private void Open(Control line, IReadOnlyList<Overlay> overlays)
	{
		foreach (var item in _items.GetChildren())
		{
			_items.RemoveChild(item);
			item.QueueFree();
		}
		foreach (var overlay in overlays) Add(_items, (int)overlay).Pressed += () => Pick(overlay);
		// By its place in the list, as the lines may not be laid out yet.
		float height = line.CustomMinimumSize.Y + line.GetParent<Control>().GetThemeConstant("separation");
		_nested.Position = new Vector2(_nested.Position.X, line.GetIndex() * height);
		_nested.Show();
	}

	private BaseButton Add(Control list, int name)
	{
		var item = Item.Instantiate<BaseButton>();
		item.Name = $"Overlay{name}";
		item.GetNode<Label>("Name").Text = NameOf((Overlay)name);
		item.MouseEntered += () => _leaving.Stop();
		item.MouseExited  += () => _leaving.Start();
		list.AddChild(item);
		return item;
	}

	private void Pick(Overlay overlay)
	{
		GetViewport().SetInputAsHandled(); // the list leaves the screen while still pressed, and the city would take the click
		Hide();
		Picked?.Invoke(overlay);
	}

	public static string NameOf(Overlay overlay) => OverlayMenu.NameOf((int)overlay) is { } name ? GameText.Own(name) : GameText.Get(OverlayMenu.Names, (int)overlay, $"{overlay}");
}
