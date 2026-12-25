using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The ramps that lean on a monument while it goes up, and the scaffolds before it, one Sprite2D each, sorted among its parts.</summary>
public partial class CityRamps : Node2D
{
	// From the middle of the cell on the left of a part to the corner of the rectangle around its ground.
	private static readonly Vector2 Corner = new(-29, -30);
	private const float RowHeight = 15;
	// Enough to come after what is in the same row, and before the next one.
	private const float OverRow = 0.5f;

	private readonly Dictionary<(Vector2I Cell, RampImage Ramp), Sprite2D> _shown = new();

	/// <summary>Shows these ramps, each at the cell on the left of its part and over some layers of blocks, and no others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<((int X, int Y) At, int Layers, RampImage Ramp)> ramps)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var ((x, y), layers, ramp) in ramps)
		{
			var cell = new Vector2I(x, y);
			gone.Remove((cell, ramp));
			if (!_shown.TryGetValue((cell, ramp), out var sprite))
			{
				sprite = new Sprite2D { Texture = SGImageLoader.LoadImage($"Data/{ramp.Image.Archive}.sg3", ramp.Image.Index), Centered = false };
				AddChild(sprite);
				_shown[(cell, ramp)] = sprite;
			}
			float down = ramp.Rows * RowHeight + OverRow; // changes the order only, as the offset takes it back
			sprite.Position = terrain.CenterOf(cell) + new Vector2(0, down);
			sprite.Offset   = Corner + new Vector2(ramp.X, ramp.Y - down - layers * TerrainTiles.LayerHeight);
		}
		foreach (var each in gone)
		{
			_shown[each].QueueFree();
			_shown.Remove(each);
		}
	}
}
