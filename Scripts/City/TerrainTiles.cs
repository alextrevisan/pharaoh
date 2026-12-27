using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// Builds, from the original images a map uses, the isometric <see cref="TileSet"/> for a TileMapLayer.
/// </summary>
public class TerrainTiles
{
	/// <summary>One cell: 58 px of image and 2 of spacing.</summary>
	private static readonly Vector2I Cell = new(60, 30);

	// Wide enough for the images of the largest scenarios, from every side, to stay under the 8192 pixels that any video card takes.
	// Godot adds two to each cell.
	private const int Columns = 128, Spacing = 2;

	/// <summary>The image of a part of a monument has only its last step, and stands this much higher for each one under it.</summary>
	public const int LayerHeight = 15;
	/// <summary>The alternatives of a tile are for each this many layers of blocks under it.</summary>
	public const int LayersApart = 3;

	// Water pace measured in the original.
	private const float FrameSeconds = 1 / 16f;

	private readonly Dictionary<GameImage, Vector2I> _positions = new();

	public TileSet TileSet { get; private set; }

	/// <summary>The source with the whole images, and the one with only what stands over the ground, at the same positions.</summary>
	public int SourceId { get; private set; }
	public int TopsId { get; private set; }

	private readonly HashSet<Vector2I> _tall = new();

	// The pictures of each source, until they become tiles.
	private readonly Tile[] _tiles, _tallTiles;
	private readonly Texture2D _whole, _above;

	/// <summary>Reads and puts together the images. It takes a while, and may be done on any thread.</summary>
	public TerrainTiles(IEnumerable<GameImage> images)
	{
		_tiles   = Load(images);
		int rows = Place(_tiles);
		_whole   = Compose(_tiles, rows, tile => tile.Frames);

		_tallTiles = _tiles.Where(tile => tile.IsTall).ToArray();
		foreach (var tile in _tallTiles) _tall.Add(_positions[tile.Image]);
		_above = Compose(_tallTiles, rows, tile => tile.Image.Frames().Select(frame => LoadPixels(frame, topOnly: true)).ToArray());
	}

	/// <summary>Makes the tiles. Only on the main thread, where Godot finishes them by itself while they are being made.</summary>
	public void Build()
	{
		TileSet = new TileSet
		{
			TileShape  = TileSet.TileShapeEnum.Isometric,
			TileLayout = TileSet.TileLayoutEnum.DiamondDown,
			TileSize   = Cell,
		};
		SourceId = TileSet.AddSource(SourceOf(_tiles, _whole));
		TopsId   = TileSet.AddSource(SourceOf(_tallTiles, _above));
	}

	private ImageTexture Compose(Tile[] tiles, int rows, Func<Tile, Image[]> framesOf)
	{
		var atlas = Image.CreateEmpty(Columns * Cell.X, rows * Cell.Y, false, Image.Format.Rgba8);
		foreach (var tile in tiles)
		{
			var frames = framesOf(tile);
			for (int i = 0; i < frames.Length; i++)
			{
				// Aligned to the bottom: that is where the base is, and the excess goes up.
				var size = frames[i].GetSize();
				var at   = (_positions[tile.Image] + new Vector2I(i * tile.Size.X, tile.Size.Y)) * Cell - new Vector2I(0, size.Y);
				atlas.BlitRect(frames[i], new Rect2I(Vector2I.Zero, size), at);
			}
		}

		atlas.FixAlphaEdges(); // otherwise smooth filtering darkens the cell edges
		return ImageTexture.CreateFromImage(atlas);
	}

	private TileSetAtlasSource SourceOf(Tile[] tiles, Texture2D texture)
	{
		var source = new TileSetAtlasSource { Texture = texture, TextureRegionSize = Cell };
		foreach (var tile in tiles)
		{
			var at = _positions[tile.Image];
			source.CreateTile(at, tile.Size);
			source.GetTileData(at, 0).TextureOrigin = Origin(tile.Size);
			foreach (int layers in MonumentPlan.LayersUnder(tile.Image))
			{
				source.CreateAlternativeTile(at, layers / LayersApart);
				source.GetTileData(at, layers / LayersApart).TextureOrigin = Origin(tile.Size) + new Vector2I(0, layers * LayerHeight);
			}
			source.SetTileAnimationFramesCount(at, tile.Frames.Length);
			for (int i = 0; i < tile.Frames.Length; i++) source.SetTileAnimationFrameDuration(at, i, FrameSeconds);
		}
		return source;
	}

	/// <summary>The alternative of a tile that is seen as in a mirror, for the few buildings that need it.</summary>
	public int MirrorOf(Vector2I at, int sourceId)
	{
		var source = (TileSetAtlasSource)TileSet.GetSource(sourceId);
		if (source.HasAlternativeTile(at, Mirrored)) return Mirrored;

		source.CreateAlternativeTile(at, Mirrored);
		var tile = source.GetTileData(at, Mirrored);
		tile.FlipH = true;
		// The flags of SetCell would turn the way to the image too, and move the large ones.
		// The space at the right of the image comes to the left.
		tile.TextureOrigin = Origin(source.GetTileSizeInAtlas(at)) + new Vector2I(Spacing, 0);
		return Mirrored;
	}
	private const int Mirrored = 1000; // far from those of the layers

	/// <summary>Whether what is at this position of the source stands over the ground, and may hide who is behind it.</summary>
	public bool IsTall(Vector2I at) => _tall.Contains(at);

	/// <summary>How many cells wide is the piece whose image is at this position.</summary>
	public int WidthOf(Vector2I at) => ((TileSetAtlasSource)TileSet.GetSource(SourceId)).GetTileSizeInAtlas(at).X;

	/// <summary>Position of the image in the source, or null if it could not be read.</summary>
	public Vector2I? Find(GameImage image) => _positions.TryGetValue(image, out var at) ? at : null;

	/// <summary>
	/// The cell given to an NxN piece is the one at its left corner. Godot would center the image on that cell;
	/// here it moves to where the base covers the NxN cells.
	/// </summary>
	private static Vector2I Origin(Vector2I size) =>
		new((1 - size.X) * Cell.X / 2, (size.Y - size.X) * Cell.Y / 2);

	private record Tile(GameImage Image, Image[] Frames, Vector2I Size)
	{
		public int Width => Size.X * Frames.Length;
		// The ground of an image is half as tall as it is wide.
		public bool IsTall => !CityMap.IsBridge(Image) && Frames.Any(frame => frame.GetHeight() > (frame.GetWidth() + 2) / 2);
	}

	// Tallest first, so the rows are well filled.
	private static Tile[] Load(IEnumerable<GameImage> images) => images.Distinct()
		.Select(image => (Image: image, Frames: image.Frames().Select(frame => LoadPixels(frame)).ToArray()))
		.Where(tile => tile.Frames.All(frame => frame != null))
		.Select(tile => new Tile(tile.Image, tile.Frames, InCells(tile.Frames[0].GetSize())))
		.OrderByDescending(tile => tile.Size.Y).ToArray();

	// Bridges stand one cell height above the one they are in, whatever their size.
	private static Image LoadPixels(GameImage image, bool topOnly = false)
	{
		var pixels = SGImageLoader.LoadPixels($"Data/{image.Archive}.sg3", image.Index, topOnly);
		if (pixels != null && Gatehouse.ShiftOf(image) is > 0 and var shift)
		{
			var shifted = Image.CreateEmpty(pixels.GetWidth() + shift, pixels.GetHeight(), false, pixels.GetFormat());
			shifted.BlitRect(pixels, new Rect2I(Vector2I.Zero, pixels.GetSize()), new Vector2I(shift, 0));
			return shifted;
		}
		if (pixels == null || !CityMap.IsBridge(image)) return pixels;
		var raised = Image.CreateEmpty(Cell.X, Cell.Y * 2, false, pixels.GetFormat());
		raised.BlitRect(pixels, new Rect2I(Vector2I.Zero, pixels.GetSize()), Vector2I.Zero);
		return raised;
	}

	private static Vector2I InCells(Vector2I pixels) =>
		new((pixels.X + Cell.X - 1) / Cell.X, (pixels.Y + Cell.Y - 1) / Cell.Y);

	/// <summary>Lays the images out in rows. Returns how many rows of cells they take.</summary>
	private int Place(Tile[] tiles)
	{
		int x = 0, y = 0, height = 0;
		foreach (var tile in tiles)
		{
			if (x + tile.Width > Columns)
			{
				x = 0;
				y += height;
				height = 0;
			}
			_positions[tile.Image] = new Vector2I(x, y);
			x += tile.Width;
			height = Math.Max(height, tile.Size.Y);
		}
		return Math.Max(1, y + height);
	}
}
