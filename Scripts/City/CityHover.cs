using System;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What the mouse shows by resting over the map: the state of the city, over its palace.</summary>
public partial class CityHover : Control
{
	/// <summary>A name and a value for each row, in the order of <see cref="Names"/>.</summary>
	[Export] public PackedScene PalaceTip { get; set; }

	private const int Tips = 68; // text section
	private static readonly int[] Names = [135, 136, 137, 138, 139, 142];

	/// <summary>Whether there is a palace at this point of the window.</summary>
	public Func<Vector2, bool> IsPalace { get; set; } = _ => false;

	// The tooltip itself comes from the scene. This only says that there is one.
	public override string _GetTooltip(Vector2 atPosition) => IsPalace(atPosition) ? GameText.Get(Tips, Names[0], "Unemployment") : string.Empty;

	public override GodotObject _MakeCustomTooltip(string forText)
	{
		if (forText.Length == 0) return null; // Godot asks even where there is nothing to tell
		var city = City.Game;
		string[] values = [$"{city.Unemployment}%", $"{city.Culture}", $"{city.Prosperity}", $"{city.Monument}", $"{city.Kingdom}", $"{city.Accounts.TaxRate}%"];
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
