using System.Linq;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.City;

/// <summary>The city terrain. TileMapLayer coordinates are the same as those of <see cref="CityMap"/>.</summary>
public partial class CityTerrain : TileMapLayer
{
	/// <summary>Area taken by the playable cells. There is nothing to show outside it.</summary>
	public Rect2 Bounds { get; private set; }

	public void ShowMap(CityMap map)
	{
		var cells = (from y in Enumerable.Range(0, map.Size)
			from x in Enumerable.Range(0, map.Size)
			where map.IsInside(x, y)
			select new Vector2I(x, y)).ToArray();
		var pieces = cells.Where(cell => map.IsDrawn(cell.X, cell.Y) && map.ImageAt(cell.X, cell.Y) != null)
			.Select(cell => (Cell: cell, Image: map.ImageAt(cell.X, cell.Y).Value)).ToArray();

		Clear();
		var tiles = new TerrainTiles(pieces.Select(piece => piece.Image));
		TileSet = tiles.TileSet;
		foreach (var (cell, image) in pieces)
			if (tiles.Find(image) is { } tile)
				SetCell(cell, tiles.SourceId, tile);

		var size = (Vector2)TileSet.TileSize;
		Bounds = cells.Select(cell => new Rect2(MapToLocal(cell) - size / 2, size))
			.Aggregate(new Rect2(MapToLocal(cells[0]), Vector2.Zero), (a, b) => a.Merge(b));
	}
}
