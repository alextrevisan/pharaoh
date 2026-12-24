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

	private const int Columns = 32;

	// Water pace measured in the original.
	private const float FrameSeconds = 1 / 16f;

	private readonly Dictionary<GameImage, Vector2I> _positions = new();

	public TileSet TileSet { get; }

	/// <summary>The only source of the <see cref="TileSet"/>.</summary>
	public int SourceId { get; }

	public TerrainTiles(IEnumerable<GameImage> images)
	{
		var tiles = Load(images);
		int rows = Place(tiles);

		var atlas = Image.CreateEmpty(Columns * Cell.X, rows * Cell.Y, false, Image.Format.Rgba8);
		foreach (var tile in tiles)
			for (int i = 0; i < tile.Frames.Length; i++)
			{
				// Aligned to the bottom: that is where the base is, and the excess goes up.
				var size = tile.Frames[i].GetSize();
				var at   = (_positions[tile.Image] + new Vector2I(i * tile.Size.X, tile.Size.Y)) * Cell - new Vector2I(0, size.Y);
				atlas.BlitRect(tile.Frames[i], new Rect2I(Vector2I.Zero, size), at);
			}

		atlas.FixAlphaEdges(); // otherwise smooth filtering darkens the cell edges
		var source = new TileSetAtlasSource { Texture = ImageTexture.CreateFromImage(atlas), TextureRegionSize = Cell };
		foreach (var tile in tiles)
		{
			var at = _positions[tile.Image];
			source.CreateTile(at, tile.Size);
			source.GetTileData(at, 0).TextureOrigin = Origin(tile.Size);
			source.SetTileAnimationFramesCount(at, tile.Frames.Length);
			for (int i = 0; i < tile.Frames.Length; i++) source.SetTileAnimationFrameDuration(at, i, FrameSeconds);
		}

		TileSet = new TileSet
		{
			TileShape  = TileSet.TileShapeEnum.Isometric,
			TileLayout = TileSet.TileLayoutEnum.DiamondDown,
			TileSize   = Cell,
		};
		SourceId = TileSet.AddSource(source);
	}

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
	}

	// Tallest first, so the rows are well filled.
	private static Tile[] Load(IEnumerable<GameImage> images) => images.Distinct()
		.Select(image => (Image: image, Frames: image.Frames().Select(LoadPixels).ToArray()))
		.Where(tile => tile.Frames.All(frame => frame != null))
		.Select(tile => new Tile(tile.Image, tile.Frames, InCells(tile.Frames[0].GetSize())))
		.OrderByDescending(tile => tile.Size.Y).ToArray();

	private static Image LoadPixels(GameImage image) => SGImageLoader.LoadPixels($"Data/{image.Archive}.sg3", image.Index);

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
