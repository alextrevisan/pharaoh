using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>What is missing in the tombs, which the player sends from here, and how the monuments go.</summary>
public partial class MonumentsReport : OverseerReport
{
	private const int Texts = 199, Goods = 23, Problems = 5;
	private const int InStorage = 1, Finished = 2, ClickToSend = 3, NothingAsked = 12, SeeTheSite = 13, SiteTip = 56, OneBlock = 57, Blocks = 58;
	private const int FirstPlural = 54;

	/// <summary>The player wants to see a monument.</summary>
	public event Action<Vector2I> Visited;

	private SavedCity _city;
	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		Refresh();
		foreach (var (monument, row) in life.MonumentsAsked.Zip(GetNode("%Monuments").GetChildren().Cast<Button>()))
		{
			var (first, second) = About(monument);
			row.Visible = true;
			row.GetNode<Label>("First").Text  = first;
			row.GetNode<Label>("Second").Text = second;
			if (monument.Progress == null) continue;
			row.TooltipText = Text(SiteTip);
			row.Pressed    += () => Visited?.Invoke(new Vector2I(monument.At.X, monument.At.Y));
		}
	}

	private void Refresh()
	{
		var list = GetNode("%Provisions");
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		var asked = _city.Provisions.Asked.ToArray();
		GetNode<Label>("%Advice").Text  = asked.Length > 0 ? Text(ClickToSend) : string.Empty;
		GetNode<Label>("%Nothing").Text = asked.Length > 0 ? string.Empty : Text(NothingAsked);
		var scene = GD.Load<PackedScene>("res://Ui/provision_row.tscn");
		foreach (int resource in asked)
		{
			var row = scene.Instantiate<Button>();
			row.GetNode<TextureRect>("Icon").Texture = CommerceReport.IconOf(resource);
			int missing = _city.Provisions.Missing(resource);
			row.GetNode<Label>("Missing").Text = missing == 0 ? Text(Finished) : AmountOf(resource, missing);
			row.GetNode<Label>("Stock").Text   = StockOf(resource);
			row.Pressed += () => Choose(resource);
			list.AddChild(row);
		}
	}

	private static string AmountOf(int resource, int loads) => IsByLoad(resource)
		? $"{loads} {GameText.Get(Goods, resource + (loads > 1 ? FirstPlural : 0), string.Empty)}"
		: $"{loads * 100} {GameText.Get(Goods, resource, string.Empty)}";

	private string StockOf(int resource)
	{
		int stock = _life.StockOf(resource), loads = stock / 100;
		return IsStone(resource) ? $"{loads} {Text(loads == 1 ? OneBlock : Blocks)}" : $"{(IsByLoad(resource) ? loads : stock)} {Text(InStorage)}";
	}

	internal static bool IsByLoad(int resource) => IsStone(resource) || resource is BuildingCatalog.Weapons or BuildingCatalog.Chariot;
	private static bool IsStone(int resource) => resource is BuildingCatalog.Stone or BuildingCatalog.Limestone or BuildingCatalog.Granite or BuildingCatalog.Sandstone;

	private void Choose(int resource)
	{
		const int completed = 32, notEnough = 30;
		int? problem = _city.Provisions.Missing(resource) == 0 ? completed : _life.MostToBury(resource) == 0 ? notEnough : null;
		if (problem is { } line)
		{
			ConfirmDialog.ShowNotice(this, GameText.Get(Problems, line, string.Empty), GameText.Get(Problems, line + 1, string.Empty));
			return;
		}
		var dialog = GD.Load<PackedScene>("res://Ui/burial_dialog.tscn").Instantiate<BurialDialog>();
		dialog.Sent += Refresh;
		AddChild(dialog);
		dialog.Open(_life, resource);
	}

	// ---- What to say of a monument.

	private (string First, string Second) About(MonumentStanding monument)
	{
		int first = monument.Number switch
		{
			SunTemple.Number         => 47,
			Sphinx.Number            => 39,
			22 or 23                 => 43,
			>= 25 and <= 27          => 51,
			28                       => 67, // the lighthouse
			29                       => 59, // the library
			30                       => 63, // the Caesareum
			>= 33 and <= 36          => 75 + (monument.Number - 33) * 4, // the royal tombs
			37                       => 71, // Abu Simbel
			>= 13 and <= 17          => 14,
			>= 3 and <= 7            => 19,
			>= 8 and <= 12           => 24,
			1 or 2                   => 29,
			_                        => 34,
		};
		bool isForTheDead = first is >= 14 and <= 34;
		if (monument.Progress is not { } progress)
		{
			(int Resource, int Blocks) needed = monument.Number switch
			{
				SunTemple.Number => (BuildingCatalog.Sandstone, SunTemple.Sandstone / 100),
				>= 25 and <= 27  => (BuildingCatalog.Sandstone, Mausoleum.Sandstone / 100),
				22 or 23         => (BuildingCatalog.Granite, Obelisk.Numbered(monument.Number)!.Blocks),
				_                => default,
			};
			if (needed.Blocks == 0) return (Text(first), Text(first + 1));
			int stored = _life.StockOf(needed.Resource) / 100;
			return ($"{Text(first)} {needed.Blocks}", $"{Text(first + 1)} {stored} {Text(stored == 1 ? OneBlock : Blocks)}");
		}
		return progress < 100 ? ($"{Text(first + 2)} {progress}% {Text(Finished)}", Text(SeeTheSite)) : (Text(first + (isForTheDead ? 4 : 3)), string.Empty);
	}

	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
