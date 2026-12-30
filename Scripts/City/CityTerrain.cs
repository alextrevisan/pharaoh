using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;

namespace pharaoh.Scripts.City;

/// <summary>
/// The city terrain. The cells of the layers are those of the view, which are the same as those of <see cref="CityMap"/> until
/// the player turns it. Everything else asks here where the cells of the map are.
/// </summary>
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
	private Reversals _reversals = Reversals.None;
	// Where the piece that each cell of the map draws is, and whose is the piece in each cell of the view.
	private readonly Dictionary<(int X, int Y), Vector2I> _places = new();
	private readonly Dictionary<Vector2I, (int X, int Y)> _owners = new();

	/// <summary>How many quarters to the right the view was turned. </summary>
	public int Turn { get; private set; }
	/// <summary>The monuments that are seen from behind.</summary>
	public System.Func<int, Reversals> ReversalsOf { private get; set; } = _ => Reversals.None;

	/// <summary>The cell of the map at a point of the window. It may be outside the map.</summary>
	public Vector2I CellUnder(Vector2 mouse) => CellAt(GetCanvasTransform().AffineInverse() * mouse);

	/// <summary>The cell of the map at this point of the city.</summary>
	public Vector2I CellAt(Vector2 point) => FromView(LocalToMap(ToLocal(point)));

	/// <summary>Where a cell of the map is in the view, and the other way around.</summary>
	public Vector2I ToView(Vector2I cell) => Turning.ToView(cell.X, cell.Y, _map.Size, Turn) is var (x, y) ? new(x, y) : cell;
	public Vector2I FromView(Vector2I cell) => Turning.FromView(cell.X, cell.Y, _map.Size, Turn) is var (x, y) ? new(x, y) : cell;

	/// <summary>Middle of a cell of the map, for what is inside this layer.</summary>
	public Vector2 MiddleOf(Vector2I cell) => MapToLocal(ToView(cell));

	/// <summary>Where a layer has what a cell of the map draws, or null if it draws nothing.</summary>
	public Vector2I? PlaceOf(TileMapLayer layer, (int X, int Y) cell) =>
		layer == _crops || layer == _bridges ? ToView(new Vector2I(cell.X, cell.Y)) : _places.TryGetValue(cell, out var place) ? place : null;

	public override void _Ready() =>
		(_gaps, _crops, _bridges, _tops, _fronts) = (GetNode<TileMapLayer>("%Gaps"), GetNode<TileMapLayer>("%Crops"), GetNode<TileMapLayer>("%Bridges"), GetNode<TileMapLayer>("%Tops"), GetNode<TileMapLayer>("%Fronts"));

	/// <summary>Shows these plants over the farms, and no others.</summary>
	public void ShowCrops(IEnumerable<((int X, int Y) At, GameImage Image)> crops)
	{
		var bare = _crops.GetUsedCells().ToHashSet();
		foreach (var (at, image) in crops)
		{
			var cell = ToView(new Vector2I(at.X, at.Y));
			if (_tiles.Find(image) is not { } tile) continue;
			bare.Remove(cell);
			if (_crops.GetCellAtlasCoords(cell) != tile) _crops.SetCell(cell, _tiles.SourceId, tile);
		}
		foreach (var cell in bare) _crops.EraseCell(cell);
	}

	/// <summary>City point for a position in half cells: column x - y and row x + y.</summary>
	public Vector2 FromHalfCells(Vector2 at) => Origin + at * TileSet.TileSize / 2;

	/// <summary>Middle of a cell of the map, which may be fractional.</summary>
	public Vector2 CenterOf(Vector2 cell)
	{
		var (x, y) = Turning.ToView(cell.X, cell.Y, _map.Size, Turn);
		return FromHalfCells(new Vector2(x - y, x + y)) + (Vector2)TileSet.TileSize / 2;
	}

	public Rect2 ToHalfCells(Rect2 area)
	{
		var half = (Vector2)TileSet.TileSize / 2;
		return new Rect2((area.Position - Origin) / half, area.Size / half);
	}

	// Corner of the rectangle around cell 0, 0.
	private Vector2 Origin => MapToLocal(Vector2I.Zero) - (Vector2)TileSet.TileSize / 2;

	/// <summary>The images that the map needs, with those of the monuments that the scenario asks for, still to be built as tiles. It takes a while, and may be done on any thread.</summary>
	public static TerrainTiles TilesOf(CityMap map, IEnumerable<int> asked) =>
		new(Turning.WithTurned(CellsOf(map).Where(cell => map.IsDrawn(cell.X, cell.Y)).Select(cell => map.ImageAt(cell.X, cell.Y)).OfType<GameImage>().Concat(Construction.Images).Concat(CityView.OverlayImages).Concat(CityView.PlantImages).Concat(MonumentPlan.ImagesOf(map.Monument)).Concat(Obelisk.ImagesFor(asked)).Concat(SunTemple.ImagesFor(asked)).Concat(Sphinx.ImagesFor(asked)).Concat(Mausoleum.ImagesFor(asked)).Concat(RoyalTomb.ImagesFor(asked)).Concat(AbuSimbel.ImagesFor(asked)).Concat(AlexandrianMonument.ImagesFor(asked))));

	private static Vector2I[] CellsOf(CityMap map) => (from y in Enumerable.Range(0, map.Size)
		from x in Enumerable.Range(0, map.Size)
		where map.IsInside(x, y)
		select new Vector2I(x, y)).ToArray();

	public void ShowMap(CityMap map, TerrainTiles tiles)
	{
		ImageOf ??= (x, y) => map.IsDrawn(x, y) ? map.ImageAt(x, y) : null;
		Clear();
		_tops.Clear();
		_bridges.Clear();
		_fronts.Clear();
		_places.Clear();
		_owners.Clear();
		_tiles  = tiles;
		_map    = map;
		TileSet = _tops.TileSet = _bridges.TileSet = _fronts.TileSet = _tiles.TileSet;
		_gaps.TileSet = _crops.TileSet = TileSet;
		_reversals    = ReversalsOf(Turn);
		foreach (var cell in CellsOf(map)) Show((cell.X, cell.Y));
		_gaps.TileMapData = TileMapData; // faster than one by one

		var limits = map.ViewLimits;
		var corner = FromHalfCells(new Vector2(limits.Left, limits.Top));
		Bounds = new Rect2(corner, FromHalfCells(new Vector2(limits.Right, limits.Bottom)) - corner);
	}

	/// <summary>Turns the view of the map that it shows, by quarters to the right from the north.</summary>
	public void TurnTo(int turn)
	{
		Turn = turn;
		ShowMap(_map, _tiles);
	}

	// The buildings that the player turned are seen as in a mirror, but not what an overlay shows in their place.
	private int TurnOf((int X, int Y) cell, GameImage image, Vector2I tile, int source) =>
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
		if (Turn != 0)
		{
			_reversals = ReversalsOf(Turn);
			cells      = cells.ToArray();
			cells      = cells.Union(Turning.WallsBeside(map, cells));
		}
		foreach (var cell in cells)
			if (!_held.Contains(cell)) Show(cell, _gaps);
	}

	/// <param name="copy">The layer that repeats this one, if it has to change with it.</param>
	private void Show((int X, int Y) cell, TileMapLayer copy = null)
	{
		if (_places.Remove(cell, out var before) && _owners[before] == cell) // otherwise another piece came there first
		{
			_owners.Remove(before);
			foreach (var layer in new[] { this, copy, _tops }) layer?.EraseCell(before);
		}
		ShowBridge(cell);
		ShowFront(cell);
		if (ImageOf(cell.X, cell.Y) is not { } image || Look(cell, image) is not { } tile) return;

		var place = PlaceOf(cell, image, tile);
		_places[cell]  = place;
		_owners[place] = cell;
		foreach (var layer in new[] { this, copy }) layer?.SetCell(place, _tiles.SourceId, tile, TurnOf(cell, image, tile, _tiles.SourceId));
		ShowTop(cell, place, image, tile);
	}

	// What stands for the image when it is seen from this side.
	private Vector2I? Look((int X, int Y) cell, GameImage image) => _tiles.Find(Turning.Of(_map, cell.X, cell.Y, image, Turn));

	private Vector2I PlaceOf((int X, int Y) cell, GameImage image, Vector2I tile)
	{
		if (Turn == 0) return new Vector2I(cell.X, cell.Y);
		// What an overlay shows in the place of a monument is not seen from behind.
		int size   = _tiles.WidthOf(tile);
		var (x, y) = image == _map.ImageAt(cell.X, cell.Y) ? _reversals.LeftOf(cell.X, cell.Y, size, Turn) : Turning.LeftOf(cell.X, cell.Y, size, Turn);
		return ToView(new Vector2I(x, y));
	}

	private void ShowBridge((int X, int Y) cell)
	{
		var place = ToView(new Vector2I(cell.X, cell.Y));
		if (_map.BridgeImageAt(cell.X, cell.Y) is { } image && Look(cell, image) is { } tile) _bridges.SetCell(place, _tiles.SourceId, tile);
		else _bridges.EraseCell(place);
	}

	// A passage is made of pieces of one cell.
	private void ShowFront((int X, int Y) cell)
	{
		var place = ToView(new Vector2I(cell.X, cell.Y));
		if (_map.ImageAt(cell.X, cell.Y) is { } image && (ImageOf(cell.X, cell.Y) ?? image) == image && Gatehouse.OverPeople(Turning.Of(image, Turn)) is { } front && _tiles.Find(front) is { } tile) _fronts.SetCell(place, _tiles.SourceId, tile);
		else _fronts.EraseCell(place);
	}

	private void ShowTop((int X, int Y) cell, Vector2I place, GameImage image, Vector2I tile)
	{
		// The whole image, as its ground is up there too.
		int layers = Cliffs.IsTop(image) ? Cliffs.Layers : LayersUnder(cell.X, cell.Y);
		if (layers > 0) _tops.SetCell(place, _tiles.SourceId, tile, layers / TerrainTiles.LayersApart);
		else if (_tiles.IsTall(tile)) _tops.SetCell(place, _tiles.TopsId, tile, TurnOf(cell, image, tile, _tiles.TopsId));
	}
}
