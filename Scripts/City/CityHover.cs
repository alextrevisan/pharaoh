using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What the mouse shows by resting over the map: what an overlay has to tell, or the state of the city over its palace.</summary>
public partial class CityHover : Control
{
	/// <summary>A name and a value for each row, in the order of <see cref="Names"/>.</summary>
	[Export] public PackedScene PalaceTip { get; set; }

	private const int Tips = 68; // text section
	private static readonly int[] Names = [135, 136, 137, 138, 139, 142];

	/// <summary>Whether there is a palace at this point of the window.</summary>
	public Func<Vector2, bool> IsPalace { get; set; } = _ => false;

	/// <summary>What the overlay tells at this point of the window, or null.</summary>
	public Func<Vector2, OverlayTip?> TipAt { get; set; } = _ => null;

	private const int TipWidth = 240;

	public override void _Ready() => AddToGroup(Tooltips.Essential);

	// The one of the palace comes from the scene. This only says that there is one.
	public override string _GetTooltip(Vector2 atPosition) => TipAt(atPosition) is { } tip ? TextOf(tip)
		: IsPalace(atPosition) ? GameText.Get(Tips, Names[0], "Unemployment") : string.Empty;

	private static string TextOf(OverlayTip tip) => tip.Words is { } words
		? string.Join("\n", tip.Stock.Select(each => $"{CommerceReport.NameOf(each.Resource)}: {each.Amount}").Prepend(GameText.Own(words, [.. tip.Values])).Where(line => line.Length > 0))
		: tip.Amount + string.Join("\n", tip.Lines.Select(line => GameText.Get(OverlayTip.Section, line, string.Empty)));

	public override GodotObject _MakeCustomTooltip(string forText)
	{
		if (forText.Length == 0) return null; // Godot asks even where there is nothing to tell
		if (forText != GameText.Get(Tips, Names[0], "Unemployment"))
			return new Label { Text = forText, ThemeTypeVariation = "TooltipLabel", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(TipWidth, 0) };
		var city = City.Game;
		string[] values = [$"{city.Workforce.Unemployment}%", $"{city.Ratings.Culture}", $"{city.Ratings.Prosperity}", $"{city.Ratings.Monument}", $"{city.Ratings.Kingdom}", $"{city.Accounts.TaxRate}%"];
		var tip = PalaceTip.Instantiate<Control>();
		for (int i = 0; i < Names.Length; i++)
		{
			var name = tip.GetChild<Label>(i * 2);
			name.Text = GameText.Get(Tips, Names[i], name.Text);
			tip.GetChild<Label>(i * 2 + 1).Text = values[i];
		}
		return tip;
	}
}
