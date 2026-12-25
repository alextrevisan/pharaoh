using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// The minimap. Measures everything in half cells, column x - y and row x + y: each one is a pixel here and
/// half a terrain cell.
/// </summary>
public partial class MinimapView : Control
{
	/// <summary>Clicked or dragged; the point is in half cells.</summary>
	public event Action<Vector2> Picked;

	private TextureRect _land;
	private ReferenceRect _view;
	private int _columnOffset; // column 0 in the texture
	private Rect2 _used;       // part of the texture that has map
	private Image _pixels;
	private readonly Dictionary<int, Image> _dots = new();

	public override void _Ready()
	{
		_land = GetNode<TextureRect>("%Land");
		_view = GetNode<ReferenceRect>("%View");
	}

	public void ShowMap(CityMap map)
	{
		_columnOffset = map.Size - 1;
		// Each dot is 2 pixels wide, and the last one starts at column 2 * (Size - 1).
		_pixels = Image.CreateEmpty(map.Size * 2, map.Size * 2 - 1, false, Image.Format.Rgba8);
		for (int y = 0; y < map.Size; y++)
			for (int x = 0; x < map.Size; x++)
				if (map.IsInside(x, y)) DrawCell(map, x, y);
		_used         = _pixels.GetUsedRect();
		_land.Texture = ImageTexture.CreateFromImage(_pixels);
		_land.Size    = _pixels.GetSize();
	}

	/// <summary>Updates the cells that changed in the displayed map.</summary>
	public void Redraw(CityMap map, IEnumerable<(int X, int Y)> cells)
	{
		foreach (var (x, y) in cells) DrawCell(map, x, y);
		((ImageTexture)_land.Texture).Update(_pixels);
	}

	private void DrawCell(CityMap map, int x, int y)
	{
		var terrain = map.TerrainAt(x, y);
		if (map.IsFerryLane(x, y)) terrain &= ~Terrain.Road;
		int number = Minimap.ImageOf(terrain, map.RandomAt(x, y));
		if (!_dots.TryGetValue(number, out var dot)) _dots[number] = dot = LoadDot(number);
		if (dot != null) _pixels.BlitRect(dot, new Rect2I(0, 0, 2, 1), new Vector2I(x - y + _columnOffset, x + y));
	}

	/// <summary>Marks the area in view, in half cells, and scrolls the minimap to keep it in the middle.</summary>
	public void ShowView(Rect2 view)
	{
		// The original rectangle starts one row before the view.
		var rect = new Rect2((view.Position + new Vector2(_columnOffset, -1)).Round(),
			Mathf.Round(view.Size.X), Mathf.Floor(view.Size.Y) + 1);
		var center = rect.GetCenter();
		float left = Scroll(center.X, _used.Position.X, _used.End.X - 2, Size.X) - _columnOffset;
		float top  = Scroll(center.Y, _used.Position.Y, _used.End.Y, Size.Y);
		// The original scrolls by whole dots: the first column is always even and the first row odd.
		left = Mathf.Floor(left / 2) * 2 + _columnOffset;
		top  = Mathf.Ceil(top / 2 - 1) * 2 + 1;
		_land.Position = new Vector2(-left, -top);
		_view.Position = _land.Position + rect.Position;
		_view.Size     = rect.Size - Vector2.One; // the line goes around the outside
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }
			or InputEventMouseMotion { ButtonMask: MouseButtonMask.Left })
			Picked?.Invoke(((InputEventMouse)@event).Position - _land.Position - new Vector2(_columnOffset, 0));
	}

	// A map smaller than the frame sits in the middle of it.
	private static float Scroll(float center, float start, float end, float size) => end - start <= size
		? (start + end - size) / 2
		: Mathf.Clamp(center - size / 2, start, end - size);

	private static Image LoadDot(int number)
	{
		var dot = SGImageLoader.LoadPixels(PharaohFiles.General, number);
		dot?.Convert(Image.Format.Rgba8);
		return dot;
	}
}
