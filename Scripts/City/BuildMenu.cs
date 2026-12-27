using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The list of buildings of a category, over the city, with the price of each.</summary>
public partial class BuildMenu : VBoxContainer
{
	private const int Names = 28, MonumentNames = 198, UpgradeNames = 189; // text sections
	private const float Lowest = 460, RaiseOfOdd = 8;

	/// <summary>One line: a plaque with the name and the price.</summary>
	[Export] public PackedScene Item { get; set; }

	/// <summary>A building was chosen, by type.</summary>
	public event Action<int> Picked;

	/// <summary>The god of the temple complex, from 0, whose altar and oracle have names of their own.</summary>
	public int GodOfComplex { get; set; }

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
				Settle();
			});
		Settle();
		Visible = entries.Count > 0;
	}

	/// <summary>The last line is a little higher when their number is odd.</summary>
	private void Settle() => OffsetBottom = Lowest - GetChildCount() % 2 * RaiseOfOdd;

	public void Close()
	{
		Clear();
		Hide();
	}

	// A monument costs nothing but its material.
	private void AddBuilding(int type) => Add(type, MonumentPlan.OfType(type) != null || Obelisk.OfType(type) != null || Mausoleum.OfType(type) != null || RoyalTomb.OfType(type) != null || AlexandrianMonument.OfType(type) != null || type is SunTemple.Type or Sphinx.Type or AbuSimbel.Type ? "" : $"{Numbers.Of(_priceOf(type))}{GameText.Get(6, 0, "Db")}", () =>
	{
		Close();
		Picked?.Invoke(type);
	});

	private void Add(int name, string price, Action run) => Add($"Item{name}", (MonumentPlan.OfType(name)?.Number ?? Obelisk.OfType(name)?.Number ?? Mausoleum.OfType(name)?.Number ?? RoyalTomb.OfType(name)?.Number ?? AlexandrianMonument.OfType(name)?.Number ?? (name == SunTemple.Type ? SunTemple.Number : name == Sphinx.Type ? Sphinx.Number : name == AbuSimbel.Type ? AbuSimbel.Number : null)) is { } monument
		? GameText.Get(MonumentNames, monument, "Monument")
		: TempleComplex.IsUpgrade(name) ? GameText.Get(UpgradeNames, GodOfComplex * 2 + name - TempleComplex.Altar, name == TempleComplex.Altar ? "Altar" : "Oracle")
		: GameText.Get(Names, name, $"Building {name}"), price, SettingsManager.Instance.ShowsProducts ? BuildingCatalog.ResourceOf(name) : 0, run);

	private void Add(string node, string text, string price, int product, Action run)
	{
		var item = Item.Instantiate<BaseButton>();
		item.Name = node;
		item.GetNode<Label>("Name").Text  = text;
		item.GetNode<Label>("Price").Text = price;
		if (product != 0) item.GetNode<TextureRect>("Product").Texture = CommerceReport.IconOf(product);
		item.Pressed += () =>
		{
			GetViewport().SetInputAsHandled(); // the item leaves the screen while still pressed, and the city would take the click
			run();
		};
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
