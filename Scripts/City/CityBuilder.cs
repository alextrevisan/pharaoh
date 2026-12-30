using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// Builds with the mouse: click or drag with the chosen tool, release to pay, right button or Esc to give
/// up. Shows the building under the mouse in green, or the cell in red if it does not fit.
/// </summary>
public partial class CityBuilder : Node2D
{
	private const float CellHeight = 30;
	private static readonly Vector2 CostOffset = new(32, -18); // from the middle of the cell, measured in the original

	[Export] public Color Pleasant { get; set; } = new(0.2f, 0.9f, 0.3f);
	/// <summary>Of the building under the mouse, where it can be built, and where the ground is free but it cannot.</summary>
	[Export] public Color Fitting { get; set; } = new(0.1f, 1, 0.12f);
	[Export] public Color Unfitting { get; set; } = new(1, 1, 1, 0.45f);
	[Export] public Color Unpleasant { get; set; } = new(1, 0.25f, 0.1f);
	[Export] public Color Water { get; set; } = new(0.15f, 0.5f, 1);
	/// <summary>Of the roads where walkers pass once in the four rounds, and of those where they pass many times.</summary>
	[Export] public Color SeldomPassed { get; set; } = new(0.25f, 0.5f, 1, 0.45f);
	[Export] public Color OftenPassed { get; set; } = new(0, 0, 0.5f, 0.6f);
	[Export] public Color Exit { get; set; } = new(0.1f, 0.9f, 0.1f, 0.6f);
	[Export] public Color Entrance { get; set; } = new(1, 0.1f, 0.1f, 0.6f);
	[Export] public Color ExitAndEntrance { get; set; } = new(1, 0.3f, 0.8f, 0.6f);
	private const int ManyTimes = 8;
	private const float FaintestReach = 0.12f, StrongestReach = 0.5f, ReachPerPoint = 0.03f;

	private CityTerrain _terrain;
	private Construction _construction;
	private Node2D _ghost;
	private (int X, int Y, GameImage Image, int Size)[] _drawn = [];
	private int _drawnTurn;
	private bool _isMirrored;
	private Polygon2D _blocked, _free; // models of one cell; a building uses one for each
	private Node2D _cells;
	private Label _cost, _size;
	private CellMarks _reach, _rounds;
	private (BuildTool? Tool, Vector2I? At, Vector2I? Inspected, bool Fits, Overlay, bool ShowsReach, bool ShowsRounds, bool IsForced)? _marked; // what the marks are of
	private Vector2I? _inspected;
	private bool _fits;
	private CellTint _doomed;

	private BuildTool? _tool;
	private Vector2I? _from; // where the drag started
	private Vector2I? _at;   // cell under the mouse
	private Vector2 _mouse;

	/// <summary>The map was pressed with a tool. This is when the original plays the sound, not on release.</summary>
	public event Action Pressed;

	/// <summary>Something important is about to be demolished. If the answer is no, the rest of the ground is cleared all the same.</summary>
	public event Action<Doubt, Action<bool>> AskToClear;

	/// <summary>A building was finished, or an attempt at one.</summary>
	public event Action<BuildResult> Built;

	/// <summary>Tells what the building would change around it.</summary>
	public Func<BuildTool, int, int, IReadOnlyList<ReachedCell>> ReachOf { private get; set; }
	/// <summary>Tells where those who leave the building would pass.</summary>
	public Func<BuildTool, int, int, IReadOnlyList<PatrolledCell>> RoundsOf { private get; set; }

	/// <summary>The same for a building that is there.</summary>
	public Func<int, int, IReadOnlyList<PatrolledCell>> RoundsFrom { private get; set; }

	/// <summary>The same for all the buildings that the overlay is about.</summary>
	public Func<IReadOnlyList<PatrolledCell>> RoundsOnOverlay { private get; set; }

	/// <summary>What the map shows of the city.</summary>
	public Overlay Overlay { private get; set; }

	/// <summary>The building that the player looks at shows where those who leave it pass. Null for none.</summary>
	public void Inspect(Vector2I? cell)
	{
		_inspected = cell;
		ShowMarks();
	}

	/// <summary>The roads or the buildings are others.</summary>
	public void ForgetMarks() => _marked = null;

	/// <summary>Tool in use, or null.</summary>
	public BuildTool? Tool
	{
		get => _tool;
		set
		{
			Cancel();
			_construction?.Abandon();
			_tool = value;
			GameCursor.Instance.Use(Pointer);
			Refresh();
		}
	}

	/// <summary>Number of the mouse pointer of the tool.</summary>
	public int Pointer => _tool == BuildTool.Clear ? GameCursor.Hoe : GameCursor.Pointer;

	public bool IsDragging => _from != null;

	/// <summary>Where the tool would be used, or null without a tool or outside the map.</summary>
	public Vector2I? Target => _tool == null ? null : _at;

	/// <summary>
	/// Where the building goes with the mouse in a cell. The tools go by the north of the map, and in the view the mouse always
	/// holds a building by its upper corner.
	/// </summary>
	private Vector2I Held(Vector2I mouse)
	{
		if (_terrain.Turn == 0 || _tool is not { Kind: not null } tool) return mouse;
		var cells = Construction.CellsOf(tool, 0, 0).ToArray();
		var first = new Vector2I(cells.Min(cell => cell.X), cells.Min(cell => cell.Y));
		var last  = new Vector2I(cells.Max(cell => cell.X), cells.Max(cell => cell.Y)) - first;
		var hold  = _terrain.Turn % 2 == 0 ? -first : new Vector2I(-first.Y, -first.X);
		var (north, south) = (_terrain.ToView(mouse) - hold, _terrain.Turn % 2 == 0 ? last : new Vector2I(last.Y, last.X));
		var (a, b) = (_terrain.FromView(north), _terrain.FromView(north + south));
		return new Vector2I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)) - first;
	}
	private Vector2I? Place => _at is { } at ? Held(at) : null;

	/// <summary>The view was turned.</summary>
	public void OnTurned()
	{
		Cancel();
		ForgetMarks();
		_at = null;
		Refresh();
	}

	/// <summary>The cells that the building in hand would take, or none.</summary>
	public (int X, int Y)[] Site => _tool is { Kind: not null } tool && Place is { } at && !IsDragging ? [.. _construction.SiteOf(tool, at.X, at.Y)] : [];

	/// <summary>Time went by, and someone may have come into the place or left it.</summary>
	public void LookAgain()
	{
		if (_tool is { Kind: not null } tool && Place is { } at && !IsDragging && _construction.MayBuild(tool, at.X, at.Y) != _fits) Refresh();
	}

	/// <summary>Turns what is about to be built. False if there is nothing that turns.</summary>
	public bool Turn()
	{
		if (_tool?.Turned() is not { } turned || turned == _tool) return false;
		_tool = turned;
		Preview();
		Refresh();
		return true;
	}

	/// <summary>Those that fill all the ground that the mouse goes through.</summary>
	private bool TakesArea => _tool is { Kind: null or { Type: BuildingCatalog.Garden or BuildingCatalog.Plaza or BuildingCatalog.Wall or BuildingCatalog.Ditch } };

	public override void _Ready()
	{
		_ghost   = GetNode<Node2D>("%Ghost");
		_blocked = GetNode<Polygon2D>("%Blocked");
		_free    = GetNode<Polygon2D>("%Free");
		_cells   = GetNode<Node2D>("%Cells");
		_cost    = GetNode<Label>("%Cost");
		_size    = GetNode<Label>("%AreaSize");
		_reach   = GetNode<CellMarks>("%Reach");
		_rounds  = GetNode<CellMarks>("%Rounds");
	}

	public override void _ExitTree() => GameCursor.Instance.Use(GameCursor.Pointer);

	/// <param name="doomed">Paints what is about to be cleared.</param>
	public void Start(CityTerrain terrain, Construction construction, CellTint doomed)
	{
		_doomed       = doomed;
		_terrain      = terrain;
		_construction = construction;
	}

	private void Finish()
	{
		var result = _construction.Commit();
		ForgetMarks();
		Refresh();
		Built?.Invoke(result);
	}

	/// <summary>Gives up the drag. Returns false if there was none.</summary>
	public bool Cancel()
	{
		if (!IsDragging) return false;
		_from = null;
		_construction.Cancel();
		_construction.Abandon();
		Refresh();
		return true;
	}

	/// <summary>The map moved under the mouse.</summary>
	public void OnViewMoved()
	{
		if (_at != null) Point(_mouse);
	}

	// While dragging, the mouse also counts over the panels.
	public override void _Input(InputEvent @event)
	{
		if (IsDragging && @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
		{
			var (from, at) = (Held(_from.Value), Held(_at ?? _from.Value));
			_from = null;
			GetViewport().SetInputAsHandled();
			if (_construction.Doubt is not Doubt.None and var doubt)
			{
				_construction.Cancel();
				Refresh();
				AskToClear?.Invoke(doubt, isYes =>
				{
					_construction.Preview(BuildTool.Clear, (from.X, from.Y), (at.X, at.Y), isYes ? doubt : Doubt.None);
					Finish();
				});
			}
			else Finish();
		}
		else if (IsDragging && @event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
		{
			Cancel();
			GetViewport().SetInputAsHandled();
		}
		else if (@event is InputEventMouseMotion motion)
		{
			if (IsDragging) Point(motion.Position);
			// If the mouse is over the map, _UnhandledInput shows it again.
			else if (_at != null)
			{
				_at = null;
				Refresh();
			}
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_tool == null || _construction == null) return;

		if (@event is InputEventMouseMotion motion) Point(motion.Position);
		else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
		{
			Point(click.Position);
			if (_at == null) return;
			Pressed?.Invoke();
			_from = _at;
			Preview();
		}
	}

	private void Point(Vector2 mouse)
	{
		_mouse = mouse;
		var cell = _terrain.CellUnder(mouse);
		if (City.Map.Contains(cell.X, cell.Y))
		{
			bool moved = _at != cell;
			_at = cell;
			if (moved && IsDragging) Preview();
		}
		else if (!IsDragging) _at = null;
		Refresh();
	}

	private void Preview()
	{
		if (_tool is not { } tool || _from is not { } start || Place is not { } at) return;
		var from = Held(start);
		_construction.Preview(tool, (from.X, from.Y), (at.X, at.Y));
		Refresh();
	}

	/// <summary>If the player wants to, what is being cleared stays on the map, in red. It must run before the map is drawn again.</summary>
	public void ShowDoomed()
	{
		if (_construction == null) return;
		bool isMarked = IsDragging && _tool == BuildTool.Clear && SettingsManager.Instance.MarksCleared;
		_terrain.Hold(isMarked ? _construction.Previewed : []);
		_doomed.Show(_terrain, isMarked ? _construction.Doomed : []);
	}

	private void ShowMarks()
	{
		(BuildTool, Vector2I)? place = _tool is { } tool && Place is { } at ? (tool, at) : null;
		var settings = SettingsManager.Instance;
		var shown    = (_tool, _at, _inspected, _fits, Overlay, settings.ShowsReach, settings.ShowsRounds, settings.ForcedWalkers);
		if (_marked == shown) return;
		_marked = shown;
		var reach    = settings.ShowsReach && place is var (kind, cell) ? ReachOf(kind, cell.X, cell.Y) : [];
		var rounds   = !settings.ShowsRounds ? []
			: _fits && place is var (walked, from) ? RoundsOf(walked, from.X, from.Y)
			: _inspected is { } looked ? RoundsFrom(looked.X, looked.Y) : RoundsOnOverlay();
		_reach.Show(reach.Select(each => (MiddleOf(each.X, each.Y), ColorOf(each))));
		_rounds.Show(rounds.Select(each => (_terrain.MiddleOf(new Vector2I(each.X, each.Y)), ColorOf(each))));
	}

	private Vector2 MiddleOf(int x, int y) => _terrain.MiddleOf(new Vector2I(x, y)) - Position;

	private Color ColorOf(PatrolledCell cell) => cell.IsExit && cell.IsEntrance ? ExitAndEntrance : cell.IsExit ? Exit : cell.IsEntrance ? Entrance
		: SeldomPassed.Lerp(OftenPassed, (Math.Min(cell.Times, ManyTimes) - 1f) / (ManyTimes - 1));

	private Color ColorOf(ReachedCell cell) => cell.Kind == ReachKind.Water ? Water with { A = StrongestReach }
		: (cell.Kind == ReachKind.Pleasant ? Pleasant : Unpleasant) with { A = Math.Min(StrongestReach, FaintestReach + ReachPerPoint * cell.Strength) };

	/// <summary>Where some cell is taken, or if the building has no picture, shows which of its cells are free.</summary>
	private void ShowCells((int X, int Y)[] cells, bool[] free)
	{
		foreach (var old in _cells.GetChildren()) old.Free();
		for (int i = 0; i < cells.Length; i++)
		{
			var cell = (Polygon2D)(free[i] ? _free : _blocked).Duplicate();
			cell.UniqueNameInOwner = false;
			cell.Visible  = true;
			cell.Position = _terrain.MiddleOf(new Vector2I(cells[i].X, cells[i].Y)) - Position;
			_cells.AddChild(cell);
		}
	}

	private void Refresh()
	{
		ShowDoomed();
		var place = Place;
		if (place is { } held) Position = _terrain.MiddleOf(held);
		var ghost  = _tool is { } tool && place is { } under ? _construction.GhostOf(tool, under.X, under.Y).ToArray() : [];
		bool shown = ghost.Length > 0;
		var cells  = shown ? _construction.SiteOf(_tool.Value, place.Value.X, place.Value.Y).ToArray() : [];
		var free   = shown ? _construction.FreeCells(_tool.Value, place.Value.X, place.Value.Y) : [];
		bool isFree     = free.All(cell => cell);
		bool isMonument = shown && _tool.Value.Kind is { IsMonument: true };
		_fits = shown && _construction.MayBuild(_tool.Value, place.Value.X, place.Value.Y);
		bool isDrawn = shown && isFree && !isMonument;
		_ghost.Visible   = isDrawn;
		_ghost.Modulate  = _fits ? Fitting : Unfitting;
		_blocked.Visible = shown && !isDrawn && cells.Length == 1;
		if (isMonument && isFree && !_fits) Array.Fill(free, false); // it has no picture to tell it
		if (!shown || isDrawn || cells.Length < 2) (cells, free) = ([], []);
		// Where the second ferry landing may go.
		var others = _construction?.OtherBanks.SelectMany(at => Construction.CellsOf(_tool.Value, at.X, at.Y)).Distinct().Except(cells).ToArray() ?? [];
		ShowCells([.. cells, .. others], [.. free, .. others.Select(_ => true)]);
		ShowMarks();
		_cost.Visible    = IsDragging && _at != null && _construction.Cost > 0;
		_size.Visible    = IsDragging && _at != null && TakesArea && SettingsManager.Instance.ShowsAreaSize;
		if (_at == null) return;

		if (isDrawn && (!ghost.SequenceEqual(_drawn) || _isMirrored != _tool.Value.IsMirrored || _drawnTurn != _terrain.Turn)) Draw(ghost, _tool.Value.IsMirrored, place.Value);
		_cost.Text     = _construction == null ? string.Empty : Numbers.Of(_construction.Cost);
		_cost.Position = GetCanvasTransform() * _terrain.MiddleOf(_at.Value) + CostOffset;
		if (!_size.Visible) return;
		var sides = (_at.Value - _from.Value).Abs() + Vector2I.One;
		_size.Text     = $"{sides.X} x {sides.Y}";
		_size.Position = _cost.Position + new Vector2(0, _cost.Visible ? _size.Size.Y : 0);
	}

	private void Draw((int X, int Y, GameImage Image, int Size)[] ghost, bool isMirrored, Vector2I place)
	{
		(_drawn, _isMirrored, _drawnTurn) = (ghost, isMirrored, _terrain.Turn);
		foreach (var old in _ghost.GetChildren()) old.Free();
		// The pieces come from the farthest to the closest, each from its north corner.
		var pieces = ghost.Select(piece =>
		{
			var (near, far) = (place + new Vector2I(piece.X, piece.Y), new Vector2I(piece.Size - 1, piece.Size - 1));
			var (a, b)      = (_terrain.ToView(near), _terrain.ToView(near + far));
			return (At: new Vector2I(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)) - _terrain.ToView(place), Image: Turning.Of(piece.Image, _terrain.Turn), piece.Size);
		});
		if (_terrain.Turn != 0) pieces = pieces.OrderBy(piece => piece.At.X + piece.At.Y);
		foreach (var ((x, y), image, size) in pieces)
		{
			var texture = GD.Load<Texture2D>($"vfs://{image.Archive}.sg3/{image.Index}.png");
			var center  = new Vector2((x - y) * CellHeight, (x + y) * CellHeight / 2);
			if (CityMap.IsBridge(image))
			{
				Add(texture, center - new Vector2(CellHeight, CellHeight * 3 / 2));
				continue;
			}
			// The base of the picture covers the whole piece and ends at its south corner.
			Add(texture, center + new Vector2(-size * CellHeight, size * CellHeight - CellHeight / 2 - texture.GetHeight()));
			if (CityAnimations.RoofOver(image) is { } roof) Add(roof.Texture, center + _terrain.CenterOf(Vector2.Zero) - _terrain.MiddleOf(Vector2I.Zero) + roof.Offset);
		}

		void Add(Texture2D texture, Vector2 at) => _ghost.AddChild(new Sprite2D { Texture = texture, Centered = false, Position = at, FlipH = isMirrored });
	}
}
