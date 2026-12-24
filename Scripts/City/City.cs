using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The city in play. For now it only shows the terrain and the interface.</summary>
public partial class City : Node2D
{
	/// <summary>Map to open, set by <see cref="GameLauncher"/> before changing scene.</summary>
	public static CityMap Map { get; set; }
	public static Scenario Scenario { get; set; }
	/// <summary>The request that opened this city, for replaying it.</summary>
	public static StartRequest Request { get; set; }

	private CityTerrain _terrain;
	private CityCamera _camera;
	private CityInterface _interface;

	public override void _Ready()
	{
		SoundManager.Instance.FadeOutMusic();
		if (Map == null) return; // scene opened directly from the editor

		_terrain   = GetNode<CityTerrain>("%Terrain");
		_camera    = GetNode<CityCamera>("%Camera");
		_interface = GetNode<CityInterface>("%Interface");

		_terrain.ShowMap(Map);
		_interface.Minimap.ShowMap(Map);
		_interface.ShowStatus(Scenario?.Funds ?? 0, 0, 0, Scenario?.StartYear ?? 0);
		_interface.NewGame        += Leave;
		_interface.Replay         += () => GameLauncher.Start(this, Request);
		_interface.AreaChanged    += () => _camera.SetArea(_interface.CityArea);
		_interface.Minimap.Picked += at => _camera.MoveTo(_terrain.FromHalfCells(at));

		_camera.Moved += () =>
		{
			_terrain.SetMapScale(_camera.Zoom.X);
			_interface.Minimap.ShowView(_terrain.ToHalfCells(_camera.View));
		};
		_camera.Bounds = _terrain.Bounds;
		_camera.SetArea(_interface.CityArea);
		_camera.MoveCornerTo(_terrain.FromHalfCells(new Vector2(Map.ViewCorner.Column, Map.ViewCorner.Row)));
	}

	public override void _Process(double delta) => _camera?.SetProcess(!_interface.HasDialog);

	public override void _UnhandledInput(InputEvent @event)
	{
		if (Map == null || _interface.HasDialog) return;

		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) _interface.Select(-1);
		else if (@event.IsActionPressed("ui_cancel"))
		{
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
