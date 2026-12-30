using System;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The city being played: terrain, interface, building and time.</summary>
public partial class City : Node2D
{
	/// <summary>City to open, set by <see cref="GameLauncher"/> before changing scenes.</summary>
	public static SavedCity Game { get; set; }
	public static CityMap Map => Game?.Map;
	/// <summary>The pictures of its terrain, put together before the scene opens.</summary>
	public static TerrainTiles Tiles { get; set; }
	/// <summary>The request that opened this city, for replaying it.</summary>
	public static StartRequest Request { get; set; }

	private const double MaxLag = 250; // milliseconds

	private const int Warnings = 19, Questions = 5; // text sections

	private Vector2 _mouse; // the last time that it was over the city

	private double _time;
	private CityTerrain _terrain;
	private CityCamera _camera;
	private CityInterface _interface;
	private CityBuilder _builder;
	private Construction _construction;
	private BuildingModels _models;
	private CityLife _life;
	private CityAudio _audio;
	private CityPainter _painter;
	private CityOrders _orders;
	private CityShortcuts _shortcuts;
	private CityGrid _grid;
	private CellTint _selected; // the building whose panel is open
	private bool _separatesThousands;

	public override void _Ready()
	{
		SoundManager.Instance.FadeOutMusic();
		if (Map == null) return; // scene opened directly from the editor

		_terrain   = GetNode<CityTerrain>("%Terrain");
		_camera    = GetNode<CityCamera>("%Camera");
		_interface = GetNode<CityInterface>("%Interface");

		_grid = GetNode<CityGrid>("%Grid");
		_terrain.LayersUnder = (x, y) => _life is { View.ShowsMonuments: false } ? 0 : CityView.LayersUnder(Game, x, y);
		Tiles.Build();
		_terrain.ReversalsOf = turn => Reversals.Of(Game, turn);
		_terrain.ShowMap(Map, Tiles);
		Tiles = null;
		_interface.Minimap.ShowMap(Game);
		SetUpConstruction();
		SetUpLife();
		ShowStatus();
		if (Request is StartMission mission) _interface.Introduce(mission.MissionId);
		var hover = GetNode<CityHover>("%Hover");
		hover.IsPalace = at => _terrain.CellUnder(at) is var cell && _life.Site.HasPalaceAt(cell.X, cell.Y);
		hover.TipAt    = at => _terrain.CellUnder(at) is var cell ? _life.View.TipAt(cell.X, cell.Y) : null;
		_interface.OverlayPicked  += _painter.Show;
		_interface.NewGame        += Leave;
		_interface.DifficultyChosen += ChangeDifficulty;
		_interface.Replay         += () => GameLauncher.Start(this, Again());
		_interface.TurnAsked      += _painter.Turn;
		_interface.AreaChanged    += () => _camera.SetArea(_interface.CityArea);
		_interface.Minimap.Picked += at => _camera.MoveTo(_terrain.FromHalfCells(at));
		_interface.Visited        += cell => _camera.MoveTo(_terrain.CenterOf(cell));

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
		_models = ReadModels();
		_construction = new Construction(Map, _models, Game) { Rules = new BareCity(Game) };
		_builder = GetNode<CityBuilder>("%Builder");
		var tints = GD.Load<PackedScene>("res://Ui/city_tints.tscn").Instantiate();
		AddChild(tints);
		MoveChild(tints, _builder.GetIndex());
		_selected = tints.GetNode<CellTint>("Selected");
		_construction.Changed += _ => _builder.ShowDoomed();
		_builder.Start(_terrain, _construction, tints.GetNode<CellTint>("Doomed"));
		_builder.ReachOf = (tool, x, y) => _life.View.ReachOf(tool, x, y);
		_builder.RoundsOf = (tool, x, y) => _life.View.RoundsOf(tool, x, y);
		_builder.RoundsFrom = (x, y) => _life.View.RoundsOf(x, y);
		_builder.RoundsOnOverlay = () => _life.View.RoundsOnOverlay();
		_builder.Pressed += () => GetNode<AudioStreamPlayer>("%Click").Play();
		_builder.Built += result =>
		{
			if (result == BuildResult.Done && _builder.Tool == BuildTool.Clear) _audio.Play(CitySounds.Demolition);
		};
		_builder.Built += result =>
		{
			if (result is BuildResult.Done or BuildResult.NoRoad && _builder.Tool?.Kind?.Type is { } built)
				foreach (int line in _life.Site.WarningsAbout(built)) _interface.Warn(GameText.Get(Warnings, line, string.Empty));
			if (result is BuildResult.Done or BuildResult.PlotsTooFar && _builder.Tool == BuildTool.House)
				foreach (int line in _life.Site.WarningsAboutHouses()) _interface.Warn(GameText.Get(Warnings, line, string.Empty));
			if (BuildWarnings.For(result, _builder.Tool) is { } warning) _interface.Warn(GameText.Get(Warnings, warning.Line, warning.Fallback));
			if (BuildWarnings.PutsToolAway(result, _builder.Tool)) _builder.Tool = null;
			ShowMoney();
		};
		_builder.AskToClear += (doubt, answer) =>
		{
			var (line, title, question) = doubt switch
			{
				Doubt.Monument      => (104, "Demolishing a monument", "Are you sure you wish to demolish this monument?"),
				Doubt.TempleComplex => (106, "Demolishing a Temple Complex", "Shall we really demolish this Temple Complex?"),
				Doubt.Fort          => (16, "Demolishing a Fort", "Are you sure you wish to decommission this Fort?"),
				_                   => (20, "Demolishing a bridge", "Are you sure?"),
			};
			_interface.Ask(GameText.Get(Questions, line, title), GameText.Get(Questions, line + 1, question), answer);
		};
		_interface.CategoryChanged += () => _builder.Tool = _interface.Category switch
		{
			BuildingMenu.Housing   => BuildTool.House,
			BuildingMenu.Roads     => BuildTool.Road,
			BuildingMenu.ClearLand => BuildTool.Clear,
			_                      => null,
		};
		_interface.BuildingPicked += type =>
		{
			_builder.Tool = BuildTool.For(BuildingCatalog.Find(type));
			if (type != SunTemple.Type && Mausoleum.OfType(type) == null || _life.Site.HasForMonuments(BuildingCatalog.Sandstone)) return;
			_interface.Warn(GameText.Get(Warnings, 162, "This monument needs sandstone"));
			if (!_life.Site.HasBuilding(BuildingCatalog.SandstoneQuarry)) _interface.Warn(GameText.Get(Warnings, 163, "Build a Sandstone Quarry"));
		};
		_interface.Undo += () =>
		{
			_builder.Cancel();
			_construction.Undo();
			ShowMoney();
		};
	}

	private void Offer() => _interface.Offer(_life.Site.Allows, type => _models[type].Cost, _life.Site.GodOfComplex);

	// Each level of difficulty has its own tables.
	private static BuildingModels ReadModels() => BuildingModels.Parse(GameFolder.ReadText(BuildingModels.FileFor(Game.Difficulty)));
	private static TaxTolerance ReadTaxTolerance() => TaxTolerance.Parse(GameFolder.ReadText(TaxTolerance.FileFor(Game.Difficulty)));
	private static FigureModels ReadFigureModels() => FigureModels.Parse(GameFolder.ReadText(FigureModels.FileFor(Game.Difficulty)));

	private void ChangeDifficulty()
	{
		Game.ChangeDifficulty(SettingsManager.Instance.Difficulty);
		_models = ReadModels();
		_construction.Models = _models;
		_life.UseTables(_models, ReadTaxTolerance(), ReadFigureModels());
		Offer();
	}

	private void SetUpLife()
	{
		_life    = new CityLife(Game, _models, reasons: EventReasons.Parse(GameFolder.ReadText(PharaohFiles.EventReasons)),
			taxes: ReadTaxTolerance(), figures: ReadFigureModels());
		_terrain.ImageOf = _life.View.ImageAt;
		_construction.Rules = _life.Site;
		_construction.Patron      = _life.Site.Patron;
		_construction.RiverEntry  = Game.Scenario.HasRiver ? Game.Scenario.RiverEntry : null;
		_interface.Report(Game, _life);
		EventTexts.Enemy = Game.Scenario.Enemy;
		_life.Taught += lesson =>
		{
			Offer();
			_interface.Teach(lesson);
		};
		_audio = GetNode<CityAudio>("%Audio");
		_audio.Start(_life, _terrain, _camera, new CityMusic(GameFolder.ReadText(PharaohFiles.CityMusic), Game.File.Mission), () => Game.Population);
		_life.Struck += (disaster, type, place) => _interface.Tell(disaster, type, place, Game);
		_life.Told   += _interface.Tell;
		_life.Told   += news =>
		{
			if (news.TellsAttack && SettingsManager.Instance.SlowsForAttacks) _interface.SlowForAttack();
		};
		_life.Announced += _interface.Announce;
		_life.AnnouncedAt += (message, place) => _interface.Announce(message, place);
		_life.Struck += (_, _, _) => _audio.Play(CitySounds.News);
		_life.Told   += _ => _audio.Play(CitySounds.News);
		_life.Announced += _ => _audio.Play(CitySounds.News);
		_life.AnnouncedAt += (_, _) => _audio.Play(CitySounds.News);
		_life.Warned += line => _interface.Warn(GameText.Get(Warnings, line, string.Empty));
		_life.RequestReady += _interface.TellReady;
		_life.RequestReady += _ => _audio.Play(CitySounds.News);
		_life.Won    += () => _interface.OpenVictory(Win);
		_life.Lost   += () => _interface.AfterNews(Lose);
		Offer();
		_painter   = new CityPainter(this, _life, _construction);
		_orders    = new CityOrders(_interface, _life, _builder, GetNode<CityFigures>("%Figures"));
		_shortcuts = new CityShortcuts(this, _interface, _life, _builder, _painter, _orders);
		_construction.Changed += _painter.Redraw;
		_interface.CompanyChosen += _orders.Choose;
		_construction.FerriesJoined += _life.Site.JoinFerries;
		_construction.Settled += (cells, kind) =>
		{
			_life.Site.OnBuilt(cells, kind);
			_interface.Minimap.Redraw(Game, cells); // only now the cells know what is on them
			Offer(); // building or undoing a monument changes what is left to build
			_painter.ShowOverBuildings(); // the roof of a storage yard does not wait for tomorrow
		};
		_life.StatusChanged += ShowStatus;
		_life.Changed += cells =>
		{
			_construction.Forget(cells);
			_painter.Mark(cells);
		};
		_painter.ShowOverBuildings();
		_painter.ShowFigures();
		_painter.ShowCrops();
	}

	private void ShowMoney()
	{
		_interface.ShowFunds(Game.Funds);
		_interface.AllowUndo(_construction.CanUndo);
	}

	private void ShowStatus()
	{
		_interface.ShowStatus(Game.Funds, Game.Population, Game.CurrentMonth, Game.CurrentYear);
		_interface.ShowHint(Request is StartMap ? null : Hints.For(Game));
	}

	/// <summary>The player may change them at any time, and build while the city is paused.</summary>
	private void ApplySettings()
	{
		var settings = SettingsManager.Instance;
		_life.ForcesWalkers       = settings.ForcedWalkers;
		_life.SharesLabor         = settings.GlobalLaborPool;
		_life.GodsMayBuild        = settings.GodsMayBuild;
		_life.Site.StoresStartClosed = settings.StoresStartClosed;
		_life.StoresChooseUsers   = settings.StoresChooseUsers;
		_life.TellsReadyAtOnce    = settings.SendsFromMessages;
		_construction.ClearsTrees = settings.ClearsTrees;
		if (_separatesThousands == settings.SeparatesThousands) return;
		_separatesThousands = settings.SeparatesThousands;
		ShowStatus();
	}

	public override void _Process(double delta)
	{
		_camera?.SetProcess(!_interface.HasDialog);
		if (_audio != null) _audio.IsStill = _interface.HasDialog || _interface.Paused;
		if (Map == null) return;
		ApplySettings();
		_painter.ShowChanges();
		if (!_interface.HasDialog)
		{
			_builder.Inspect(null);
			_selected.Show(_terrain, []);
		}
		_grid.Refresh(_builder.Target, delta);
		_orders.ShowOrders(CellUnderMouse());
		if (_interface.HasDialog || _interface.Paused || _shortcuts.IsTakingPicture) return;

		// A hiccup must not turn into a race to catch up with the clock.
		_time = Math.Min(_time + delta * 1000, MaxLag);
		double step = GameSpeed.StepMilliseconds(SettingsManager.Instance.GameSpeed);
		if (_time < step) return;
		bool isAnotherDay = false;
		for (; _time >= step; _time -= step)
		{
			var passed = _life.Advance();
			if (passed is TimePassed.Month or TimePassed.Year)
			{
				ShowStatus();
				if (Game.CurrentMonth % MonthsBetweenSaves == 0) CitySaves.Autosave(Game);
				if (passed == TimePassed.Year)
				{
					CitySaves.SaveYear(Game);
					if (SettingsManager.Instance.DeletesOldMessages) _interface.DeleteOldMessages();
				}
			}
			isAnotherDay |= passed != TimePassed.Step;
		}
		if (SettingsManager.Instance.MovesGame && _builder.Site is { Length: > 0 } site) _life.Site.MakeRoom(site);
		_builder.LookAgain();
		_painter.ShowChanges();
		if (isAnotherDay) // once for all the days that went by
		{
			_painter.ShowCrops();
			_painter.ShowOverlayChanges();
		}
		_painter.ShowFigures();
	}

	private const int MonthsBetweenSaves = 6;

	/// <summary>Cuts pieces out of what the city looks like now, around people and animals.</summary>
	private Func<PersonReport, Texture2D> Views()
	{
		const int side = 50, feet = 12;
		if (DisplayServer.GetName() == "headless") return null;
		var city = GetViewport().GetTexture().GetImage();
		return person =>
		{
			var middle = _terrain.GetGlobalTransformWithCanvas() * _terrain.CenterOf(new Vector2(person.X, person.Y)) - new Vector2(0, feet);
			return ImageTexture.CreateFromImage(city.GetRegion(new Rect2I((Vector2I)middle - new Vector2I(side, side) / 2, side, side)));
		};
	}

	/// <summary>The cell of the city under the mouse, or null over the panels.</summary>
	internal Vector2I? CellUnderMouse()
	{
		if (GetViewport().GuiGetHoveredControl() is not (null or CityHover)) return null;
		var cell = _terrain.CellUnder(_mouse);
		return Map.Contains(cell.X, cell.Y) ? cell : null;
	}

	internal void CloseAt(Vector2I at, bool isClosed)
	{
		_life.Commands.CloseAt(at.X, at.Y, isClosed);
		_painter.ShowOverlayChanges();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion) _mouse = motion.Position;
		if (Map == null || _interface.HasDialog) return;

		if (@event is InputEventKey { Pressed: true } key && Shortcuts.Find(key) is { } shortcut)
		{
			GetViewport().SetInputAsHandled();
			// Only the speed goes on changing while the key is held.
			if (!key.Echo || shortcut is Shortcuts.Faster or Shortcuts.Slower) _shortcuts.Do(shortcut);
		}
		else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } click)
		{
			if (SettingsManager.Instance.DismissesWarnings) _interface.DismissWarnings();
			if (_orders.AreAwaited) _orders.GiveUp();
			else if (_interface.CloseMenu()) return;
			else if (_terrain.CellUnder(click.Position) is var cell && Map.Contains(cell.X, cell.Y))
				Inform(cell);
		}
		else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press)
		{
			if (_orders.Command(_terrain.CellUnder(press.Position))) GetViewport().SetInputAsHandled();
		}
		else if (@event.IsActionPressed("ui_cancel"))
		{
			if (_builder.Cancel()) return;
			if (_orders.AreAwaited) _orders.GiveUp();
			else if (_interface.CloseMenu()) return;
			else Leave();
		}
	}

	/// <summary>Forts show their company, ships the orders they may take, and everything else has a report.</summary>
	private void Inform(Vector2I cell)
	{
		bool isLit = SettingsManager.Instance.LightsSelected;
		if (_life.Commands.CompanyAt(cell.X, cell.Y) is { } company && (company.Count > 0 || company.IsHome))
		{
			_audio.Play(_life.View.AskedSoundAt(cell.X, cell.Y));
			_orders.Asked = company;
			_interface.Inform(company, () => _orders.Asked = null);
			Light();
		}
		else if (_life.Commands.ShipAt(cell.X, cell.Y) is { } ship) _interface.Inform(ship, () => _orders.Choose(ship));
		else
		{
			var report = _life.Records.ReportOn(cell.X, cell.Y);
			if (report.People.Count == 0) _audio.Play(_life.View.AskedSoundAt(cell.X, cell.Y));
			_interface.Inform(report, Views(), _life.Commands.InstructionsAt(cell.X, cell.Y), person => _audio.Play(CityView.AnimalSound(person.Type)),
				SettingsManager.Instance.ClosesBuildings && _life.Commands.IsClosedAt(cell.X, cell.Y) is { } isClosed ? (isClosed, closed => CloseAt(cell, closed)) : null);
			_builder.Inspect(cell);
			if (report.People.Count == 0) Light();
		}

		void Light() => _selected.Show(_terrain, isLit ? _construction.BuildingAt(cell.X, cell.Y) : []);
	}

	private void Win()
	{
		var result = Victory.ResultOf(Game);
		if (Request is StartMap) Leave(); // a standalone map is not part of the family history
		else
		{
			SaveManager.RecordVictory(FamilyHome.FamilyName, result);
			GameLauncher.Bequeath(Game);
			MissionResults.Result = result;
			GetTree().ChangeSceneToFile("res://Ui/mission_results.tscn");
		}
	}

	/// <summary>The mission from its start, also for those that come from a saved game.</summary>
	private static StartRequest Again() => Request is LoadSave && Game.File.Mission >= 0 ? new StartMission(Game.File.Mission) : Request;

	private void Lose()
	{
		DefeatScreen.Again = Again();
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);
		GetTree().ChangeSceneToFile("res://Ui/defeat.tscn");
	}

	private void Leave()
	{
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
