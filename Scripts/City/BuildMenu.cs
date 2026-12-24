using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The list of buildings of a category, over the city, with the price of each.</summary>
public partial class BuildMenu : VBoxContainer
{
	private const int Names = 28, MonumentNames = 198; // text sections

	/// <summary>One line: a plaque with the name and the price.</summary>
	[Export] public PackedScene Item { get; set; }

	/// <summary>A building was chosen, by type.</summary>
	public event Action<int> Picked;

	private Func<int, int> _priceOf;

	public void Open(IReadOnlyList<MenuEntry> entries, Func<int, int> priceOf)
	{
		_priceOf = priceOf;
		Clear();
		foreach (var entry in entries)
			if (entry.Items.Count == 0) AddBuilding(entry.Type);
			else Add(entry.Type, ">", () =>
			{
				Clear();
				foreach (int type in entry.Items) AddBuilding(type);
			});
		Visible = entries.Count > 0;
	}

	public void Close()
	{
		Clear();
		Hide();
	}

	// A monument costs nothing but its material.
	private void AddBuilding(int type) => Add(type, type == BuildingCatalog.Monument ? "" : $"{_priceOf(type)}{GameText.Get(6, 0, "Db")}", () =>
	{
		Close();
		Picked?.Invoke(type);
	});

	private void Add(int name, string price, Action run)
	{
		var item = Item.Instantiate<BaseButton>();
		item.Name = $"Item{name}";
		item.GetNode<Label>("Name").Text  = name == BuildingCatalog.Monument
			? GameText.Get(MonumentNames, Mastaba.Small, "Small Mastaba") : GameText.Get(Names, name, $"Building {name}");
		item.GetNode<Label>("Price").Text = price;
		item.Pressed += run;
		AddChild(item);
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
