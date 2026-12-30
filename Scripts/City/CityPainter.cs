using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Draws the city as it is now: the ground, the people, what moves over the buildings and the map in the corner, from the side and with the overlay that the player chose.</summary>
/// <param name="city">The scene, with the nodes that show each thing.</param>
internal sealed class CityPainter(Node city, CityLife life, Construction construction)
{
	private readonly CityTerrain _terrain       = city.GetNode<CityTerrain>("%Terrain");
	private readonly CityCamera _camera         = city.GetNode<CityCamera>("%Camera");
	private readonly CityInterface _interface   = city.GetNode<CityInterface>("%Interface");
	private readonly CityBuilder _builder       = city.GetNode<CityBuilder>("%Builder");
	private readonly CityFigures _figures       = city.GetNode<CityFigures>("%Figures");
	private readonly CityAnimations _animations = city.GetNode<CityAnimations>("%Animations");
	private readonly CityFarmhands _farmhands   = city.GetNode<CityFarmhands>("%Farmhands");
	private readonly CityRamps _ramps           = city.GetNode<CityRamps>("%Ramps");
	private readonly CityPiles _piles           = city.GetNode<CityPiles>("%Piles");
	private readonly CityGrid _grid             = city.GetNode<CityGrid>("%Grid");

	// At full speed there are many steps in a frame, and in a flood each one changes the map.
	private readonly HashSet<(int X, int Y)> _changed = [];
	private Overlay _lastOverlay; // the space bar goes back to it

	/// <summary>These cells changed, for the next <see cref="ShowChanges"/>.</summary>
	public void Mark(IReadOnlyCollection<(int X, int Y)> cells) => _changed.UnionWith(cells);

	/// <summary>Draws at once all that changed in the life of the city since the last time.</summary>
	public void ShowChanges()
	{
		if (_changed.Count == 0) return;
		Redraw(_changed);
		_changed.Clear();
		_interface.AllowUndo(construction.CanUndo);
		ShowOverBuildings();
	}

	public void Redraw(IReadOnlyCollection<(int X, int Y)> cells)
	{
		_terrain.Redraw(City.Map, cells);
		_interface.Minimap.Redraw(City.Game, cells);
		life.View.ForgetRounds();
		_builder.ForgetMarks();
		_grid.Forget();
	}

	/// <summary>What the overlay tells of the buildings may be other each day, and when the player closes one.</summary>
	public void ShowOverlayChanges()
	{
		_terrain.Redraw(City.Map, life.View.TakeOverlayChanges());
		ShowOverBuildings();
	}

	public void ShowCrops() => _terrain.ShowCrops(life.View.VisibleCrops());

	public void ShowFigures()
	{
		_figures.Show(_terrain, life.View.VisibleFigures());
		_farmhands.Show(_terrain, life.View.VisibleFarmhands());
		_interface.Minimap.Mark(life.View.MinimapMarks());
	}

	public void ShowOverBuildings()
	{
		_animations.Show(_terrain, life.View.MovingImages());
		_ramps.Show(_terrain, life.View.VisibleRamps());
		_piles.Show(_terrain, life.View.VisiblePiles());
	}

	public void Show(Overlay overlay)
	{
		if (overlay == life.View.Overlay) return;
		_lastOverlay = overlay == Overlay.Normal ? life.View.Overlay : Overlay.Normal;
		_terrain.Redraw(City.Map, life.View.Choose(overlay));
		_builder.Overlay = overlay;
		_interface.ShowOverlay(overlay);
		ShowCrops();
		ShowOverBuildings();
		ShowFigures();
	}

	public void ShowLastOverlay() => Show(_lastOverlay);

	/// <summary>Looks at the city from another side, with the same place in the middle. Nothing changes in the city.</summary>
	/// <param name="quarters">To the right of how it is now, or null to look from the north.</param>
	public void Turn(int? quarters)
	{
		const int directions = 17; // text section, with eight of them
		string[] names = ["North", "East", "South", "West"];
		int turn = Turning.Normal(quarters is { } more ? _terrain.Turn + more : 0);
		if (turn == _terrain.Turn) return;
		ShowChanges();
		var middle = _terrain.CellAt(_camera.Position);
		_builder.OnTurned();
		// What moves over the buildings stays where it was made.
		_animations.Show(_terrain, []);
		_ramps.Show(_terrain, []);
		_piles.Show(_terrain, []);
		_farmhands.Show(_terrain, []);
		life.View.Turn = turn;
		_terrain.TurnTo(turn);
		_interface.Minimap.ShowMap(City.Game, turn);
		ShowCrops();
		_grid.OnTurned();
		ShowOverBuildings();
		ShowFigures();
		_camera.MoveTo(_terrain.CenterOf(middle));
		_interface.Warn(GameText.Get(directions, 2 * turn, names[turn]));
	}
}
