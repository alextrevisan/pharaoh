using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The city in play. For now it only shows the terrain; Esc goes back to the menus.</summary>
public partial class City : Node2D
{
	/// <summary>Map to open, set by <see cref="GameLauncher"/> before changing scene.</summary>
	public static CityMap Map { get; set; }

	public override void _Ready()
	{
		SoundManager.Instance.FadeOutMusic();
		if (Map == null) return; // scene opened directly from the editor

		var terrain = GetNode<CityTerrain>("%Terrain");
		terrain.ShowMap(Map);
		var camera = GetNode<CityCamera>("%Camera");
		camera.Bounds = terrain.Bounds;
		camera.MoveTo(terrain.MapToLocal(new Vector2I(Map.Start.X, Map.Start.Y)));
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel")) return;
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
