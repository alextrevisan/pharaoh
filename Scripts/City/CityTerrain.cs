using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

namespace pharaoh.Scripts.City;

/// <summary>The city terrain. TileMapLayer coordinates are the same as those of <see cref="CityMap"/>.</summary>
public partial class CityTerrain : TileMapLayer
{
	/// <summary>What the view may show: the playable cells, without the jagged teeth they form at the edge.</summary>
	public Rect2 Bounds { get; private set; }

	/// <summary>
	/// Zoomed out, the map uses smooth filtering. A shifted copy of it underneath covers the gaps that
	/// any scale but the whole ones opens between the cells.
	/// </summary>
	public void SetMapScale(float scale)
	{
		_gaps.Visible = scale != Mathf.Round(scale);
		TextureFilter = _crops.TextureFilter = _tops.TextureFilter = _fronts.TextureFilter = scale < 1 ? TextureFilterEnum.Linear : TextureFilterEnum.Nearest;
	}

	// The fronts are the part of a passage that hides who walks under it.
	// The tops are what stands over the ground. The figures are sorted among them, and are hidden by what is in front.
	private TileMapLayer _gaps, _crops, _bridges, _tops, _fronts;

	/// <summary>How many layers of blocks of a monument are under what the cell shows.</summary>
	public System.Func<int, int, int> LayersUnder { private get; set; } = (_, _) => 0;
	/// <summary>What each cell draws, or null if another one draws it. An overlay changes it.</summary>
	public System.Func<int, int, GameImage?> ImageOf { private get; set; }
	/// <summary>Those that show what is on the ground, from the lowest.</summary>
	public IReadOnlyList<TileMapLayer> Layers => [this, _crops, _tops, _bridges];

	private HashSet<(int X, int Y)> _held = [];
	private TerrainTiles _tiles;
	private CityMap _map;

	/// <summary>The cell at a point of the window. It may be outside the map.</summary>
	public Vector2I CellUnder(Vector2 mouse) => LocalToMap(ToLocal(GetCanvasTransform().AffineInverse() * mouse));

	/// <summary>The cell at this point of the city.</summary>
	public Vector2I CellAt(Vector2 point) => LocalToMap(ToLocal(point));

	public override void _Ready() =>
		(_gaps, _crops, _bridges, _tops, _fronts) = (GetNode<TileMapLayer>("%Gaps"), GetNode<TileMapLayer>("%Crops"), GetNode<TileMapLayer>("%Bridges"), GetNode<TileMapLayer>("%Tops"), GetNode<TileMapLayer>("%Fronts"));

	/// <summary>Shows these plants over the farms, and no others.</summary>
	public void ShowCrops(IEnumerable<((int X, int Y) At, GameImage Image)> crops)
	{
		var bare = _crops.GetUsedCells().ToHashSet();
		foreach (var (at, image) in crops)
		{
			var cell = new Vector2I(at.X, at.Y);
			if (_tiles.Find(image) is not { } tile) continue;
			bare.Remove(cell);
			if (_crops.GetCellAtlasCoords(cell) != tile) _crops.SetCell(cell, _tiles.SourceId, tile);
		}
		foreach (var cell in bare) _crops.EraseCell(cell);
	}

	/// <summary>City point for a position in half cells: column x - y and row x + y.</summary>
	public Vector2 FromHalfCells(Vector2 at) => Origin + at * TileSet.TileSize / 2;

	/// <summary>Middle of a cell, which may be fractional.</summary>
	public Vector2 CenterOf(Vector2 cell) =>
		FromHalfCells(new Vector2(cell.X - cell.Y, cell.X + cell.Y)) + (Vector2)TileSet.TileSize / 2;

	public Rect2 ToHalfCells(Rect2 area)
	{
		var half = (Vector2)TileSet.TileSize / 2;
		return new Rect2((area.Position - Origin) / half, area.Size / half);
	}

	// Corner of the rectangle around cell 0, 0.
	private Vector2 Origin => MapToLocal(Vector2I.Zero) - (Vector2)TileSet.TileSize / 2;

	/// <summary>The images that the map needs, with those of the monuments that the scenario asks for, still to be built as tiles. It takes a while, and may be done on any thread.</summary>
	public static TerrainTiles TilesOf(CityMap map, IEnumerable<int> asked) =>
		new(PiecesOf(map, CellsOf(map)).Select(piece => piece.Image).Concat(Construction.Images).Concat(CityLife.OverlayImages).Concat(CityLife.PlantImages).Concat(MonumentPlan.ImagesOf(map.Monument)).Concat(Obelisk.ImagesFor(asked)).Concat(SunTemple.ImagesFor(asked)).Concat(Sphinx.ImagesFor(asked)).Concat(Mausoleum.ImagesFor(asked)).Concat(RoyalTomb.ImagesFor(asked)).Concat(AbuSimbel.ImagesFor(asked)).Concat(AlexandrianMonument.ImagesFor(asked)));

	private static Vector2I[] CellsOf(CityMap map) => (from y in Enumerable.Range(0, map.Size)
		from x in Enumerable.Range(0, map.Size)
		where map.IsInside(x, y)
		select new Vector2I(x, y)).ToArray();

	private static (Vector2I Cell, GameImage Image)[] PiecesOf(CityMap map, Vector2I[] cells) =>
		cells.Where(cell => map.IsDrawn(cell.X, cell.Y) && map.ImageAt(cell.X, cell.Y) != null)
			.Select(cell => (Cell: cell, Image: map.ImageAt(cell.X, cell.Y).Value)).ToArray();

	public void ShowMap(CityMap map, TerrainTiles tiles)
	{
		var cells  = CellsOf(map);
		var pieces = PiecesOf(map, cells);

		ImageOf ??= (x, y) => map.IsDrawn(x, y) ? map.ImageAt(x, y) : null;
		Clear();
		_tops.Clear();
		_bridges.Clear();
		_fronts.Clear();
		_tiles  = tiles;
		_map    = map;
		TileSet = _tops.TileSet = _bridges.TileSet = _fronts.TileSet = _tiles.TileSet;
		foreach (var (cell, image) in pieces)
			if (_tiles.Find(image) is { } tile)
			{
				SetCell(cell, _tiles.SourceId, tile, TurnOf(cell, image, tile, _tiles.SourceId));
				ShowTop(cell, image, tile);
			}

		foreach (var cell in cells)
		{
			ShowBridge(map, cell);
			ShowFront(map, cell);
		}

		_gaps.TileSet     = TileSet;
		_gaps.TileMapData = TileMapData;
		_crops.TileSet    = TileSet;

		var limits = map.ViewLimits;
		var corner = FromHalfCells(new Vector2(limits.Left, limits.Top));
		Bounds = new Rect2(corner, FromHalfCells(new Vector2(limits.Right, limits.Bottom)) - corner);
	}

	// The buildings that the player turned are seen as in a mirror, but not what an overlay shows in their place.
	private int TurnOf(Vector2I cell, GameImage? image, Vector2I tile, int source) =>
		_map.IsMirrored(cell.X, cell.Y) && image == _map.ImageAt(cell.X, cell.Y) ? _tiles.MirrorOf(tile, source) : 0;

	/// <summary>These cells go on showing what they show now, whatever changes there, and no others.</summary>
	public void Hold(IReadOnlyCollection<(int X, int Y)> cells)
	{
		if (cells.Count == 0 && _held.Count == 0) return;
		var before = _held;
		_held = [.. cells];
		before.ExceptWith(_held);
		if (before.Count > 0) Redraw(_map, before);
	}

	/// <summary>Updates the cells that changed in the displayed map.</summary>
	public void Redraw(CityMap map, IEnumerable<(int X, int Y)> cells)
	{
		foreach (var (x, y) in cells)
		{
			if (_held.Contains((x, y))) continue;
			var image = ImageOf(x, y);
			var tile  = image is { } known ? _tiles.Find(known) : null;
			foreach (var layer in new[] { this, _gaps })
				if (tile is { } at) layer.SetCell(new Vector2I(x, y), _tiles.SourceId, at, TurnOf(new Vector2I(x, y), image, at, _tiles.SourceId));
				else layer.EraseCell(new Vector2I(x, y));
			ShowTop(new Vector2I(x, y), image, tile);
			ShowBridge(map, new Vector2I(x, y));
			ShowFront(map, new Vector2I(x, y));
		}
	}

	private void ShowBridge(CityMap map, Vector2I cell)
	{
		if (map.BridgeImageAt(cell.X, cell.Y) is { } image && _tiles.Find(image) is { } tile) _bridges.SetCell(cell, _tiles.SourceId, tile);
		else _bridges.EraseCell(cell);
	}

	private void ShowFront(CityMap map, Vector2I cell)
	{
		if (map.ImageAt(cell.X, cell.Y) is { } image && (ImageOf(cell.X, cell.Y) ?? image) == image && Gatehouse.OverPeople(image) is { } front && _tiles.Find(front) is { } tile) _fronts.SetCell(cell, _tiles.SourceId, tile);
		else _fronts.EraseCell(cell);
	}

	private void ShowTop(Vector2I cell, GameImage? image, Vector2I? tile)
	{
		// The whole image, as its ground is up there too.
		int layers = image is { } shown && Cliffs.IsTop(shown) ? Cliffs.Layers : LayersUnder(cell.X, cell.Y);
		if (tile is { } high && layers > 0) _tops.SetCell(cell, _tiles.SourceId, high, layers / TerrainTiles.LayersApart);
		else if (tile is { } at && _tiles.IsTall(at)) _tops.SetCell(cell, _tiles.TopsId, at, TurnOf(cell, image, at, _tiles.TopsId));
		else _tops.EraseCell(cell);
	}
}
