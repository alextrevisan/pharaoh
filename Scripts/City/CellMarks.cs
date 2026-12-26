using System.Collections.Generic;
using System.Linq;
using Godot;

namespace pharaoh.Scripts.City;

/// <summary>Cells of the map painted with a color that lets them be seen through.</summary>
public partial class CellMarks : Node2D
{
	private static readonly Vector2[] Cell = [new(-30, 0), new(0, -15), new(30, 0), new(0, 15)];

	private (Vector2 At, Color Color)[] _cells = [];

	/// <summary>How many cells it paints now.</summary>
	public int Count => _cells.Length;

	/// <summary>Paints these cells, by their middle, and no others.</summary>
	public void Show(IEnumerable<(Vector2 At, Color Color)> cells)
	{
		_cells = cells.ToArray();
		QueueRedraw();
	}

	public override void _Draw()
	{
		foreach (var (at, color) in _cells) DrawColoredPolygon(Cell.Select(corner => at + corner).ToArray(), color);
	}
}
