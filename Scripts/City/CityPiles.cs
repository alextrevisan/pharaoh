using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The food in the granaries, with a Sprite2D for each pile.</summary>
public partial class CityPiles : Node2D
{
	private const string Archive = "Data/Pharaoh_General.sg3";
	private const int FirstFood = 2287;
	// Enough to come after the granary itself, and before what is in the next row.
	private const float OverBuilding = 0.5f;

	// From the corner of the cell that shows the granary, in the order in which they fill up.
	private static readonly Vector2[] Places = [new(110, -73), new(126, -64), new(145, -55), new(161, -47), new(94, -66), new(111, -57), new(130, -47), new(147, -38)];

	private readonly Dictionary<Vector2I, (int[] Foods, Node2D Piles)> _shown = new();

	/// <summary>Shows these piles, and no others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<((int X, int Y) At, IReadOnlyList<int> Foods)> granaries)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var ((x, y), foods) in granaries)
		{
			var cell = new Vector2I(x, y);
			if (gone.Remove(cell))
			{
				if (_shown[cell].Foods.SequenceEqual(foods)) continue;
				_shown[cell].Piles.QueueFree();
			}
			_shown[cell] = (foods.ToArray(), Make(foods, terrain.CenterOf(cell)));
		}
		foreach (var cell in gone)
		{
			_shown[cell].Piles.QueueFree();
			_shown.Remove(cell);
		}
	}

	private Node2D Make(IReadOnlyList<int> foods, Vector2 center)
	{
		var piles = new Node2D { Position = center + new Vector2(0, OverBuilding) };
		for (int i = 0; i < foods.Count; i++)
			piles.AddChild(new Sprite2D
			{
				Texture  = SGImageLoader.LoadImage(Archive, FirstFood + foods[i] - 1),
				Centered = false,
				Offset   = CityAnimations.SingleCell + Places[i] - new Vector2(0, OverBuilding),
			});
		AddChild(piles);
		return piles;
	}
}
