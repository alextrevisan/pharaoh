using System.Collections.Generic;
using Godot;

namespace pharaoh.Scripts.City;

/// <summary>What some cells of the map show, drawn again over them in the color of this node.</summary>
public partial class CellTint : Node2D
{
	/// <summary>How many cells have it now.</summary>
	public int Count { get; private set; }

	public void Show(CityTerrain terrain, IReadOnlyCollection<(int X, int Y)> cells)
	{
		if (cells.Count == 0 && Count == 0) return;
		Count         = cells.Count;
		TextureFilter = terrain.TextureFilter;
		var layers = terrain.Layers;
		while (GetChildCount() < layers.Count) AddChild(new TileMapLayer { YSortEnabled = true, UseParentMaterial = true });
		for (int i = 0; i < layers.Count; i++)
		{
			var (from, copy) = (layers[i], GetChild<TileMapLayer>(i));
			copy.TileSet = from.TileSet;
			copy.Clear();
			foreach (var (x, y) in cells)
			{
				var cell = new Vector2I(x, y);
				if (from.GetCellSourceId(cell) is >= 0 and var source) copy.SetCell(cell, source, from.GetCellAtlasCoords(cell), from.GetCellAlternativeTile(cell));
			}
		}
	}
}
