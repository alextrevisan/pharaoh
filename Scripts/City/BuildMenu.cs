using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The list of buildings of a category, over the city, with the price of each. It lists the overlays too.</summary>
public partial class BuildMenu : VBoxContainer
{
	private const int Names = 28, MonumentNames = 198; // text sections

	/// <summary>One line: a plaque with the name and the price.</summary>
	[Export] public PackedScene Item { get; set; }

	/// <summary>A building was chosen, by type.</summary>
	public event Action<int> Picked;

	/// <summary>An overlay was chosen.</summary>
	public event Action<Overlay> OverlayPicked;

	private const int OverlayWidth = 160, ItemHeight = 20;

	private Func<int, int> _priceOf;

	public void Open(IReadOnlyList<MenuEntry> entries, Func<int, int> priceOf)
	{
		_priceOf = priceOf;
		Clear();
		foreach (var entry in entries)
			if (entry.Items.Count == 0) AddBuilding(entry.Type);
			else Add(entry.Type, "", () =>
			{
				Clear();
				foreach (int type in entry.Items) AddBuilding(type);
			});
		Visible = entries.Count > 0;
	}

	public void OpenOverlays()
	{
		Clear();
		foreach (var (name, items) in OverlayMenu.Entries)
			if (items.Count == 0) AddOverlay((Overlay)name);
			else Add($"Overlay{name}", GameText.Get(OverlayMenu.Names, name, $"Overlay {name}"), null, () =>
			{
				Clear();
				foreach (var item in items) AddOverlay(item);
			});
		Show();
	}

	private void AddOverlay(Overlay overlay) => Add($"Overlay{(int)overlay}", NameOf(overlay), null, () =>
	{
		Close();
		OverlayPicked?.Invoke(overlay);
	});

	public static string NameOf(Overlay overlay) => GameText.Get(OverlayMenu.Names, (int)overlay, $"{overlay}");

	public void Close()
	{
		Clear();
		Hide();
	}

	// A monument costs nothing but its material.
	private void AddBuilding(int type) => Add(type, MonumentPlan.OfType(type) != null ? "" : $"{_priceOf(type)}{GameText.Get(6, 0, "Db")}", () =>
	{
		Close();
		Picked?.Invoke(type);
	});

	private void Add(int name, string price, Action run) => Add($"Item{name}", MonumentPlan.OfType(name) is { } plan
		? GameText.Get(MonumentNames, plan.Number, "Monument") : GameText.Get(Names, name, $"Building {name}"), price, run);

	private void Add(string node, string text, string price, Action run)
	{
		var item = Item.Instantiate<BaseButton>();
		item.Name = node;
		item.GetNode<Label>("Name").Text  = text;
		item.GetNode<Label>("Price").Text = price;
		if (price == null) Narrow(item);
		item.Pressed += () =>
		{
			GetViewport().SetInputAsHandled(); // the item leaves the screen while still pressed, and the city would take the click
			run();
		};
		AddChild(item);
	}

	/// <summary>Without a place for the price, the name takes the whole item.</summary>
	private static void Narrow(BaseButton item)
	{
		item.CustomMinimumSize   = new Vector2(OverlayWidth, ItemHeight);
		item.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
		item.GetNode<Label>("Name").SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	private void Clear()
	{
		foreach (var item in GetChildren())
		{
			RemoveChild(item);
			item.QueueFree();
		}
	}
}
