using System;
using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What each key of the city does. Which key it is comes from <see cref="Shortcuts"/>, as the player may change them at any time.</summary>
internal sealed class CityShortcuts
{
	private readonly City _city;
	private readonly CityInterface _interface;
	private readonly CityLife _life;
	private readonly CityBuilder _builder;
	private readonly CityPainter _painter;
	private readonly CityOrders _orders;
	private readonly CityTerrain _terrain;
	private readonly CityCamera _camera;
	private readonly Dictionary<string, Action> _actions;
	private readonly (string Kind, Action<int> Run)[] _numbered; // those that are followed by a number

	/// <summary>The city stands still while its picture is taken.</summary>
	public bool IsTakingPicture { get; private set; }

	public CityShortcuts(City city, CityInterface ui, CityLife life, CityBuilder builder, CityPainter painter, CityOrders orders)
	{
		(_city, _interface, _life, _builder, _painter, _orders) = (city, ui, life, builder, painter, orders);
		_terrain = city.GetNode<CityTerrain>("%Terrain");
		_camera  = city.GetNode<CityCamera>("%Camera");
		_actions = new Dictionary<string, Action>
		{
			[Shortcuts.Pause]     = () => _interface.Paused = !_interface.Paused,
			[Shortcuts.Faster]    = () => _interface.ChangeSpeed(1),
			[Shortcuts.Slower]    = () => _interface.ChangeSpeed(-1),
			[Shortcuts.Undo]      = _interface.AskUndo,
			[Shortcuts.Save]      = () => _interface.Open("save_game_dialog"),
			[Shortcuts.Load]      = () => _interface.Open("load_game_dialog"),
			[Shortcuts.QuickSave] = QuickSave,
			[Shortcuts.QuickLoad] = QuickLoad,
			[Shortcuts.Picture]   = TakePicture,
			[Shortcuts.Screen]    = () => Keep(_city.GetViewport().GetTexture()?.GetImage(), "screen"),
			[Shortcuts.MinimapPicture] = () => Keep(_interface.Minimap.Picture, "map"),
			[Shortcuts.FullScreen] = GameWindow.Toggle,
			[Shortcuts.Kingdom]   = _interface.OpenKingdom,
			[Shortcuts.TurnLeft]  = () => _painter.Turn(1),
			[Shortcuts.TurnRight] = () => _painter.Turn(-1),
			[Shortcuts.North]     = () => _painter.Turn(null),
			[Shortcuts.Turn]      = () => _builder.Turn(),
			[Shortcuts.Clone]     = Clone,
			[Shortcuts.Close]     = CloseUnderMouse,
			[Shortcuts.Grid]      = ToggleGrid,
			[Shortcuts.LastOverlay] = () => ChangeOverlay(_painter.ShowLastOverlay),
		};
		_numbered =
		[
			(Shortcuts.GoTo, GoToBookmark), (Shortcuts.Mark, SetBookmark), (Shortcuts.Overseer, _interface.Visit), (Shortcuts.Category, _interface.SelectIfOpen),
			(Shortcuts.Build, Build), (Shortcuts.Overlay, number => ChangeOverlay(() => Toggle((Overlay)number))),
		];
	}

	/// <summary>Does what a key asks for, by the name that <see cref="Shortcuts.Find"/> gives it.</summary>
	public void Do(string shortcut)
	{
		if (_actions.TryGetValue(shortcut, out var act)) act();
		else
			foreach (var (kind, run) in _numbered)
				if (Shortcuts.Is(shortcut, kind, out int number)) run(number);
	}

	/// <summary>While someone waits for orders, the keys of the overlays are orders for them, and change nothing on the map.</summary>
	private void ChangeOverlay(Action change)
	{
		if (!_orders.AreAwaited) change();
	}

	private void Toggle(Overlay overlay) => _painter.Show(_life.View.Overlay == overlay ? Overlay.Normal : overlay);

	private static void ToggleGrid()
	{
		SettingsManager.Instance.ShowsGrid = !SettingsManager.Instance.ShowsGrid;
		SettingsManager.Instance.SaveSettings();
	}

	private void GoToBookmark(int number)
	{
		if (City.Game.BookmarkAt(number) is var (x, y)) _camera.MoveTo(_terrain.CenterOf(new Vector2(x, y)));
	}

	private void SetBookmark(int number)
	{
		var cell = _terrain.CellAt(_camera.Position);
		if (!City.Map.Contains(cell.X, cell.Y)) return;
		City.Game.SetBookmark(number, cell.X, cell.Y);
		_interface.Warn(GameText.Own("Bookmark {0} is here", number + 1));
	}

	private void Build(int type)
	{
		if (_life.Site.Allows(type)) _interface.Pick(type);
	}

	private void Clone()
	{
		if (_city.CellUnderMouse() is not { } at || _life.Commands.ToolAt(at.X, at.Y) is not { } tool) return;
		int category = tool == BuildTool.House ? BuildingMenu.Housing : tool == BuildTool.Road ? BuildingMenu.Roads : BuildingMenu.CategoryOf(tool.Kind.Type);
		if (category < 0) return;
		_orders.GiveUp();
		_interface.Hold(category);
		_builder.Tool = tool;
	}

	private void CloseUnderMouse()
	{
		if (_city.CellUnderMouse() is not { } at || _life.Commands.IsClosedAt(at.X, at.Y) is not { } isClosed) return;
		_city.CloseAt(at, !isClosed);
		_interface.Warn(isClosed ? GameText.Own("The building is enabled") : GameText.Own("The building is disabled"));
	}

	private async void QuickSave()
	{
		bool isSaved = await CitySaves.QuickSave(City.Game);
		if (IsCityOpen) _interface.Warn(isSaved ? GameText.Own("Game saved") : GameText.Own("The game could not be saved"));
	}

	private void QuickLoad()
	{
		Errands.Finish(); // it may still be on its way to the disk
		string path = CitySaves.QuickPath;
		if (!System.IO.File.Exists(path)) _interface.Warn(GameText.Own("There is no quick save"));
		else _interface.Ask(GameText.Own("Quick load"), GameText.Own("Go back to the last quick save?"), isYes =>
		{
			if (isYes) GameLauncher.Start(_city, new LoadSave(path));
		});
	}

	private async void TakePicture()
	{
		if (IsTakingPicture) return;
		IsTakingPicture = true;
		_interface.Warn(GameText.Own("Taking a picture of the city..."));
		string path = await CityPicture.Take(_city, _terrain.Bounds);
		if (!IsCityOpen) return;
		IsTakingPicture = false;
		TellPicture(path);
	}

	private async void Keep(Image picture, string name)
	{
		string path = picture == null ? null : await CityPicture.Save(picture, name);
		if (IsCityOpen) TellPicture(path);
	}

	private void TellPicture(string path) =>
		_interface.Warn(path == null ? GameText.Own("The picture could not be taken") : GameText.Own("Picture saved in {0}", path));

	/// <summary>The player may leave while something is written.</summary>
	private bool IsCityOpen => GodotObject.IsInstanceValid(_city) && _city.IsInsideTree();
}
