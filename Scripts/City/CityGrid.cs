using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The lines between the cells where something may be built, over the whole map or only around the mouse.</summary>
public partial class CityGrid : Node2D
{
	private const Terrain Taken = Terrain.Building | Terrain.Road | Terrain.Water | Terrain.Rock | Terrain.Tree | Terrain.Garden | Terrain.Wall | Terrain.Gate | Terrain.Ditch | Terrain.Dune | Terrain.Unmapped;
	private const int Reach = 8; // cells around the mouse
	private const double Pause = 0.5; // seconds between two times that a change of the map is drawn

	private static readonly Vector2 North = new(0, -15), East = new(30, 0), South = new(0, 15), West = new(-30, 0);

	[Export] public Color Line { get; set; } = new(0, 0, 0, 0.3f);

	private (bool IsWhole, Vector2I? Around) _shown;
	private bool _isOld;
	private double _age;

	/// <summary>How many lines there are now.</summary>
	public int Count { get; private set; }

	/// <summary>The map changed.</summary>
	public void Forget() => _isOld = true;

	/// <summary>All the lines are in other places, and cannot wait.</summary>
	public void OnTurned() => (_isOld, _age) = (true, Pause);

	/// <param name="around">The cell where the player is about to build, or null.</param>
	public void Refresh(Vector2I? around, double delta)
	{
		var settings = SettingsManager.Instance;
		var wanted   = (settings.ShowsGrid, settings.ShowsGrid || !settings.ShowsGridAround ? null : around);
		_age += delta;
		if (wanted == _shown && !(_isOld && _age >= Pause)) return;
		(_shown, _isOld, _age) = (wanted, false, 0);
		QueueRedraw();
	}

	public override void _Draw()
	{
		var lines = new List<Vector2>();
		if (City.Map is { } map && (_shown.IsWhole || _shown.Around != null))
		{
			var terrain = GetNode<CityTerrain>("%Terrain");
			// By the cells of the view, as the lines are at the sides of each one there.
			var (from, to) = _shown.Around is { } around && terrain.ToView(around) is var at ? (at - Vector2I.One * Reach, at + Vector2I.One * Reach) : (Vector2I.Zero, Vector2I.One * (map.Size - 1));
			bool IsFree(int x, int y) => x >= from.X && y >= from.Y && x <= to.X && y <= to.Y && terrain.FromView(new Vector2I(x, y)) is var cell
				&& map.Contains(cell.X, cell.Y) && (map.TerrainAt(cell.X, cell.Y) & Taken) == 0;
			for (int y = from.Y; y <= to.Y; y++)
				for (int x = from.X; x <= to.X; x++)
				{
					if (!IsFree(x, y)) continue;
					var middle = terrain.MapToLocal(new Vector2I(x, y));
					// Each cell has the two lines at its north. Those at the south belong to the next ones, if they are free.
					Add(West, North);
					Add(North, East);
					if (!IsFree(x + 1, y)) Add(East, South);
					if (!IsFree(x, y + 1)) Add(South, West);

					void Add(Vector2 a, Vector2 b)
					{
						lines.Add(middle + a);
						lines.Add(middle + b);
					}
				}
		}
		Count = lines.Count / 2;
		if (Count > 0) DrawMultiline(lines.ToArray(), Line);
	}
}
