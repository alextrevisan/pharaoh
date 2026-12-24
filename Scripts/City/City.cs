using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The city in play: terrain, interface and building. Time does not pass yet.</summary>
public partial class City : Node2D
{
	/// <summary>Map to open, set by <see cref="GameLauncher"/> before changing scene.</summary>
	public static CityMap Map { get; set; }
	public static Scenario Scenario { get; set; }
	/// <summary>The request that opened this city, for replaying it.</summary>
	public static StartRequest Request { get; set; }

	/// <summary>Where the city continues from, or null if it starts now.</summary>
	public static SavedCity Saved { get; set; }

	private const int Warnings = 19; // text section

	private CityTerrain _terrain;
	private CityCamera _camera;
	private CityInterface _interface;
	private CityBuilder _builder;
	private Construction _construction;

	public override void _Ready()
	{
		SoundManager.Instance.FadeOutMusic();
		if (Map == null) return; // scene opened directly from the editor

		_terrain   = GetNode<CityTerrain>("%Terrain");
		_camera    = GetNode<CityCamera>("%Camera");
		_interface = GetNode<CityInterface>("%Interface");

		_terrain.ShowMap(Map);
		_interface.Minimap.ShowMap(Map);
		SetUpConstruction();
		_interface.ShowStatus(_construction.Funds, Saved?.Population ?? 0, Saved?.CurrentMonth ?? 0,
			Saved?.CurrentYear ?? Scenario?.StartYear ?? 0);
		_interface.NewGame        += Leave;
		_interface.Replay         += () => GameLauncher.Start(this, Request);
		_interface.AreaChanged    += () => _camera.SetArea(_interface.CityArea);
		_interface.Minimap.Picked += at => _camera.MoveTo(_terrain.FromHalfCells(at));

		_camera.Moved += () =>
		{
			_terrain.SetMapScale(_camera.Zoom.X);
			_interface.Minimap.ShowView(_terrain.ToHalfCells(_camera.View));
			_builder.OnViewMoved();
		};
		_camera.Bounds = _terrain.Bounds;
		_camera.SetArea(_interface.CityArea);
		_camera.MoveCornerTo(_terrain.FromHalfCells(new Vector2(Map.ViewCorner.Column, Map.ViewCorner.Row)));
	}

	private void SetUpConstruction()
	{
		string costs = GameFolder.ReadText(BuildingCosts.FileFor(SettingsManager.Instance.Difficulty));
		_construction = new Construction(Map, BuildingCosts.Parse(costs), Saved?.Funds ?? Scenario?.Funds ?? 0);
		_construction.Changed += cells =>
		{
			_terrain.Redraw(Map, cells);
			_interface.Minimap.Redraw(Map, cells);
		};

		_builder = GetNode<CityBuilder>("%Builder");
		_builder.Start(_terrain, _construction);
		_builder.Pressed += () => GetNode<AudioStreamPlayer>("%Click").Play();
		_builder.Built += result =>
		{
			if (result == BuildResult.OutOfCredit) _interface.Warn(GameText.Get(Warnings, 1, "Out of credit!"));
			if (result == BuildResult.PlotsTooFar) _interface.Warn(GameText.Get(Warnings, 60, "Some plots are too far from a road"));
			if (result == BuildResult.Blocked && _builder.Tool != BuildTool.Clear)
				_interface.Warn(GameText.Get(Warnings, 0, "Must build on cleared land"));
			ShowMoney();
		};
		_interface.CategoryChanged += () => _builder.Tool = _interface.Category switch
		{
			0 => BuildTool.House,
			1 => BuildTool.Road,
			2 => BuildTool.Clear,
			_ => null,
		};
		_interface.Undo += () =>
		{
			_builder.Cancel();
			_construction.Undo();
			ShowMoney();
		};
	}

	private void ShowMoney()
	{
		_interface.ShowFunds(_construction.Funds);
		_interface.AllowUndo(_construction.CanUndo);
	}

	public override void _Process(double delta) => _camera?.SetProcess(!_interface.HasDialog);

	public override void _UnhandledInput(InputEvent @event)
	{
		if (Map == null || _interface.HasDialog) return;

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) _interface.Select(-1);
		else if (@event.IsActionPressed("ui_cancel"))
		{
			if (_builder.Cancel()) return;
			if (_interface.Category >= 0) _interface.Select(-1);
			else Leave();
		}
	}

	private void Leave()
	{
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
