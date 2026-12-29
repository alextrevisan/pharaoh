using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The goods that the buildings hold and the marks of the empty houses and of the overlays, with a Sprite2D for each pile.</summary>
public partial class CityPiles : Node2D
{
	// Enough to come after the building itself, and before what is in the next row.
	private const float OverBuilding = 0.5f;

	private readonly Dictionary<Vector2I, (IReadOnlyList<Pile> Piles, Node2D Node)> _shown = new();

	/// <summary>Shows these piles, and no others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<((int X, int Y) At, IReadOnlyList<Pile> Piles)> buildings)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var ((x, y), piles) in buildings)
		{
			var cell = new Vector2I(x, y);
			if (gone.Remove(cell))
			{
				if (_shown[cell].Piles.SequenceEqual(piles)) continue;
				_shown[cell].Node.QueueFree();
			}
			_shown[cell] = (piles, Make(piles, terrain.CenterOf(cell)));
		}
		foreach (var cell in gone)
		{
			_shown[cell].Node.QueueFree();
			_shown.Remove(cell);
		}
	}

	private Node2D Make(IReadOnlyList<Pile> piles, Vector2 center)
	{
		var node = new Node2D { Position = center + new Vector2(0, OverBuilding) };
		foreach (var pile in piles)
		{
			var texture = SGImageLoader.LoadImage($"Data/{pile.Archive}.sg3", pile.Image);
			var offset  = CityAnimations.SingleCell + new Vector2(pile.X, pile.Y - (pile.IsFromBottom ? texture.GetHeight() : 0) - OverBuilding);
			node.AddChild(new Sprite2D
			{
				Texture  = texture,
				Centered = false,
				FlipH    = pile.MirroredIn > 0,
				Offset   = pile.MirroredIn > 0 ? CityAnimations.Mirror(offset, texture.GetWidth(), pile.MirroredIn) : offset,
			});
		}
		AddChild(node);
		return node;
	}
}
