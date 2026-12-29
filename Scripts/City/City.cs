using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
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

	private Overlay _lastOverlay; // the space bar goes back to it
	private bool _isStill;        // while its picture is taken
	private Vector2 _mouse;       // the last time that it was over the city

	private double _time;
	private CityTerrain _terrain;
	private CityCamera _camera;
	private CityInterface _interface;
	private CityBuilder _builder;
	private Construction _construction;
	private BuildingModels _models;
	private CityLife _life;
	private CityAudio _audio;
	private CityFigures _figures;
	private CompanyOrders _company; // the one that waits for orders
	private CompanyOrders _asked;   // the one whose window is open
	private ShipOrders _ship;       // the same, of a ship
	private CityAnimations _animations;
	private CityFarmhands _farmhands;
	private CityRamps _ramps;
	private CityPiles _piles;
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
		_interface.OverlayPicked  += Show;
		_interface.NewGame        += Leave;
		_interface.DifficultyChosen += ChangeDifficulty;
		_interface.Replay         += () => GameLauncher.Start(this, Again());
		_interface.TurnAsked      += turns => TurnView(turns is { } more ? _terrain.Turn + more : 0);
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
		_construction = new Construction(Map, _models, Game) { FertilityAt = Game.FertilityAt };
		_builder = GetNode<CityBuilder>("%Builder");
		var tints = GD.Load<PackedScene>("res://Ui/city_tints.tscn").Instantiate();
		AddChild(tints);
		MoveChild(tints, _builder.GetIndex());
		_selected = tints.GetNode<CellTint>("Selected");
		_construction.Changed += _ => _builder.ShowDoomed();
		_construction.Changed += Redraw;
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
			if (result == BuildResult.OutOfCredit) _interface.Warn(GameText.Get(Warnings, 1, "Out of credit!"));
			if (result == BuildResult.PlotsTooFar) _interface.Warn(GameText.Get(Warnings, 60, "Some plots are too far from a road"));
			if (result == BuildResult.NoRoad) _interface.Warn(_builder.Tool?.Kind is { IsShrine: true }
				? GameText.Get(Warnings, 205, "Shrines must be within two spaces of a road to affect the city") : GameText.Get(Warnings, 9, "This building needs road access"));
			if (result == BuildResult.WrongSite) WarnAboutSite(_builder.Tool?.Kind);
			if (result == BuildResult.NoWall) _interface.Warn(GameText.Get(Warnings, 39, "Must be next to a Wall to send out a patrol"));
			if (result == BuildResult.OnlyOne) _interface.Warn(GameText.Get(Warnings, 2, "You can only have one building of this type"));
			if (result == BuildResult.NoPalace) _interface.Warn(GameText.Get(Warnings, 87, "Your city cannot collect taxes without a Palace."));
			if (result == BuildResult.NoComplex) _interface.Warn(GameText.Get(Warnings, 71, "You must build a Temple Complex first"));
			if (result == BuildResult.HasUpgrade) _interface.Warn(GameText.Get(Warnings, 72, "A Temple Complex can have only one Oracle and one Altar."));
			if (result == BuildResult.NotOnComplex) _interface.Warn(GameText.Get(Warnings, 73, "You must place Oracles and Altars on a Temple Complex."));
			if (result == BuildResult.Done && _builder.Tool?.Kind?.Type is { } sacred && (TempleComplex.Has(sacred) || TempleComplex.IsUpgrade(sacred))) _builder.Tool = null;
			if (result == BuildResult.TooManyForts) _interface.Warn(GameText.Get(Warnings, 50, "Your army has its full complement of Forts"));
			if (result == BuildResult.TooManyDocks) _interface.Warn(GameText.Get(Warnings, 204, "You may only have 10 docks active at once"));
			if (result == BuildResult.TooManyWarshipWharves) _interface.Warn(GameText.Get(Warnings, 82, "Your city has its full complement of Warship Wharves"));
			if (result == BuildResult.NoGraniteForSmallObelisk) _interface.Warn(GameText.Get(Warnings, 83, "You need 100 blocks of granite to build a small obelisk"));
			if (result == BuildResult.NoGraniteForLargeObelisk) _interface.Warn(GameText.Get(Warnings, 84, "You need 200 blocks of granite to build a large obelisk"));
			if (result == BuildResult.ObeliskUnderWay) _interface.Warn(GameText.Get(Warnings, 86, "You may only build one obelisk at a time"));
			if (result == BuildResult.NoSandstoneForSunTemple) _interface.Warn(GameText.Get(Warnings, 88, "You need 220 blocks of sandstone to build a sun temple"));
			if (result == BuildResult.SunTempleUnderWay) _interface.Warn(GameText.Get(Warnings, 89, "You can only have one sun temple under construction at a time"));
			if (result == BuildResult.NoSandstoneForMausoleum) _interface.Warn(GameText.Get(Warnings, 188, "You need 240 blocks of sandstone to build a mausoleum"));
			if (result == BuildResult.NoWayToWater) _interface.Warn(GameText.Get(Warnings, 212, "Monument's causeway must lead to water"));
			if (result == BuildResult.NotInCliff) _interface.Warn(GameText.Get(Warnings, 247, "Must build entirely over rocks"));
			if (result == BuildResult.NoWayIn) _interface.Warn(GameText.Get(Warnings, 0, "Must build on cleared land"));
			if (result == BuildResult.Done && _builder.Tool?.Kind?.Type is { } placed && (placed is SunTemple.Type or Sphinx.Type or AbuSimbel.Type || Obelisk.OfType(placed) != null || Mausoleum.OfType(placed) != null || RoyalTomb.OfType(placed) != null || AlexandrianMonument.OfType(placed) != null)) _builder.Tool = null;
			if (result == BuildResult.NoRiver) _interface.Warn(GameText.Get(Warnings, 54, "This inland lake has no access to the sea."));
			if (result == BuildResult.BusyBridge) _interface.Warn(GameText.Get(Warnings, 53, "Can't demolish Bridge with people on it"));
			if (result == BuildResult.NeedsOtherBank) _interface.Warn(GameText.Get(Warnings, 65, "Please place the other Ferry Landing"));
			if (result == BuildResult.NoOtherBank) _interface.Warn(GameText.Get(Warnings, 66, "There is no valid spot for this Ferry Landing"));
			if (result == BuildResult.Blocked && _builder.Tool != BuildTool.Clear)
				_interface.Warn(GameText.Get(Warnings, 0, "Must build on cleared land"));
			if (result == BuildResult.Done && MonumentPlan.OfType(_builder.Tool?.Kind?.Type ?? 0) != null) _builder.Tool = null;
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
		_interface.CompanyChosen  += Choose;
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

	private void WarnAboutSite(BuildingKind kind)
	{
		var (line, fallback) = kind?.Site switch
		{
			Site.Groundwater => (74, "This structure needs groundwater. Build on a grassy area."),
			Site.NearWater   => (19, "Build Clay Pits close to water"),
			Site.NearRock or Site.NearAnyRock => (20, "Build this next to rocky areas"),
			Site.NearOre     => (20, "Build this next to rocky areas"),
			Site.Farmland    => (18, "Build farms on meadow (look for yellow grass)"),
			Site.Road        => (64, "You can only build Roadblocks on roads"),
			Site.Crossing when kind.Type == BuildingCatalog.FestivalSquare => (213, "Build the Festival Square over a road intersection"),
			Site.Crossing    => (75, "You must place this entertainment venue over an intersection."),
			Site.ThickWall   => (47, "You can only build Towers on thick Walls"),
			Site.NearTrees   => (21, "Build Wood Cutters next to trees"),
			Site.Shore       => (23, "Scout along the river to find a suitable site"),
			Site.Bank        => (23, "Scout along the river to find a suitable site"),
			Site.River       => (23, "Scout along the river to find a suitable site"),
			_                => (56, "Build Reed Gatherers near marshland."),
		};
		_interface.Warn(GameText.Get(Warnings, line, fallback));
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
		_construction.IsOccupied = _life.Site.IsOccupied;
		_construction.IsIndestructible = _life.Site.IsIndestructible;
		_construction.MonumentAt = _life.Site.MonumentAt;
		_construction.HasBuilding = _life.Site.HasBuilding;
		_construction.LandAt = _life.View.LandAt;
		_construction.HasAllForts = () => _life.Site.HasAllForts;
		_construction.WhyNoObelisk = _life.Site.WhyNoObelisk;
		_construction.WhyNoSunTemple = _life.Site.WhyNoSunTemple;
		_construction.HasSandstoneForMausoleum = () => _life.Site.HasSandstoneForMausoleum;
		_construction.HasAllDocks = () => _life.Site.HasAllDocks;
		_construction.HasAllWarshipWharves = () => _life.Site.HasAllWarshipWharves;
		_construction.LoneFerryAt = _life.Site.LoneFerryAt;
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
		_figures = GetNode<CityFigures>("%Figures");
		_animations = GetNode<CityAnimations>("%Animations");
		_farmhands  = GetNode<CityFarmhands>("%Farmhands");
		_ramps = GetNode<CityRamps>("%Ramps");
		_piles = GetNode<CityPiles>("%Piles");
		_construction.FerriesJoined += _life.Site.JoinFerries;
		_construction.Settled += (cells, kind) =>
		{
			_life.Site.OnBuilt(cells, kind);
			_interface.Minimap.Redraw(Game, cells); // only now the cells know what is on them
			Offer(); // building or undoing a monument changes what is left to build
			ShowOverBuildings(); // the roof of a storage yard does not wait for tomorrow
		};
		_life.StatusChanged += ShowStatus;
		_life.Changed += cells =>
		{
			_construction.Forget(cells);
			_changed.UnionWith(cells);
		};
		ShowOverBuildings();
		ShowFigures();
		_terrain.ShowCrops(_life.View.VisibleCrops());
	}

	// At full speed there are many steps in a frame, and in a flood each one changes the map.
	private readonly HashSet<(int X, int Y)> _changed = [];

	/// <summary>Draws at once all that changed in the life of the city since the last time.</summary>
	private void ShowChanges()
	{
		if (_changed.Count == 0) return;
		Redraw(_changed);
		_changed.Clear();
		_interface.AllowUndo(_construction.CanUndo);
		ShowOverBuildings();
	}

	/// <summary>Looks at the city from another side, with the same place in the middle. Nothing changes in the city.</summary>
	private void TurnView(int turn)
	{
		const int directions = 17; // text section, with eight of them
		string[] names = ["North", "East", "South", "West"];
		turn = Turning.Normal(turn);
		if (turn == _terrain.Turn) return;
		ShowChanges();
		var middle = _terrain.CellAt(_camera.Position);
		_builder.OnTurned();
		// What moves over the buildings stays where it was made.
		_animations.Show(_terrain, []);
		_ramps.Show(_terrain, []);
		_piles.Show(_terrain, []);
		_farmhands.Show(_terrain, []);
		_life.View.Turn = turn;
		_terrain.TurnTo(turn);
		_interface.Minimap.ShowMap(Game, turn);
		_terrain.ShowCrops(_life.View.VisibleCrops());
		_grid.OnTurned();
		ShowOverBuildings();
		ShowFigures();
		_camera.MoveTo(_terrain.CenterOf(middle));
		_interface.Warn(GameText.Get(directions, 2 * turn, names[turn]));
	}

	private void Redraw(IReadOnlyCollection<(int X, int Y)> cells)
	{
		_terrain.Redraw(Map, cells);
		_interface.Minimap.Redraw(Game, cells);
		_life?.View.ForgetRounds();
		_builder.ForgetMarks();
		_grid.Forget();
	}

	private void ShowFigures()
	{
		_figures.Show(_terrain, _life.View.VisibleFigures());
		_farmhands.Show(_terrain, _life.View.VisibleFarmhands());
		_interface.Minimap.Mark(_life.View.MinimapMarks());
	}

	private void ShowOverBuildings()
	{
		_animations.Show(_terrain, _life.View.MovingImages());
		_ramps.Show(_terrain, _life.View.VisibleRamps());
		_piles.Show(_terrain, _life.View.VisiblePiles());
	}

	private void Show(Overlay overlay)
	{
		if (overlay == _life.View.Overlay) return;
		_lastOverlay = overlay == Overlay.Normal ? _life.View.Overlay : Overlay.Normal;
		_terrain.Redraw(Map, _life.View.Choose(overlay));
		_builder.Overlay = overlay;
		_interface.ShowOverlay(overlay);
		_terrain.ShowCrops(_life.View.VisibleCrops());
		ShowOverBuildings();
		ShowFigures();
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
		ShowChanges();
		if (!_interface.HasDialog)
		{
			_builder.Inspect(null);
			_selected.Show(_terrain, []);
		}
		_grid.Refresh(_builder.Target, delta);
		ShowOrders();
		if (_interface.HasDialog || _interface.Paused || _isStill) return;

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
		ShowChanges();
		if (isAnotherDay) // once for all the days that went by
		{
			_terrain.ShowCrops(_life.View.VisibleCrops());
			_terrain.Redraw(Map, _life.View.TakeOverlayChanges());
			ShowOverBuildings();
		}
		ShowFigures();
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

	/// <summary>The left button picks a company or a ship, and then sends it where the next click is.</summary>
	private bool Command(Vector2 position)
	{
		var cell = _terrain.CellUnder(position);
		if (_interface.Category >= 0 || !Map.Contains(cell.X, cell.Y)) return false;
		if (_company is { Exists: true } chosen)
		{
			if (chosen.IsAway || chosen.IsCursed) return true; // it does not listen
			chosen.Send(cell.X, cell.Y);
			Choose((CompanyOrders)null);
			return true;
		}
		if (_ship is { Exists: true } sailing)
		{
			sailing.Send(cell.X, cell.Y);
			Choose((ShipOrders)null);
			return true;
		}
		if (_life.Commands.ShipAt(cell.X, cell.Y) is { Obeys: true } ship)
		{
			Choose(ship);
			return true;
		}
		if (_life.Commands.CompanyAt(cell.X, cell.Y) is not { } company || company.Count == 0 && !SettingsManager.Instance.ShowsTroops) return false;
		Choose(company);
		return true;
	}

	/// <summary>The mouse pointer tells what whoever waits for orders would do in the cell under it, and its company stands out.</summary>
	private void ShowOrders()
	{
		var cell = _interface.HasDialog || _interface.Category >= 0 ? null : CellUnderMouse();
		int pointer = _builder.Pointer;
		if (cell is { } at)
		{
			if (_company is { Exists: true } company) pointer = (int)_life.View.PointerFor(company, at.X, at.Y);
			else if (_ship is { Exists: true } ship) pointer = (int)_life.View.PointerFor(ship, at.X, at.Y);
		}
		GameCursor.Instance.Use(pointer);
		_figures.Light(!SettingsManager.Instance.LightsCompany ? 0 : (_company ?? _asked)?.Number ?? (cell is { } over ? _life.Commands.CompanyAt(over.X, over.Y)?.Number ?? 0 : 0));
	}

	private void Choose(CompanyOrders company)
	{
		_company = company;
		_ship    = null;
		if (company == null) _interface.CloseTroops();
		else if (SettingsManager.Instance.ShowsTroops) _interface.ShowTroops(company);
		_interface.ShowChosen(company == null || SettingsManager.Instance.ShowsTroops ? null : GameText.Get(138, company.Name, string.Empty).Trim('"'));
	}

	private void Choose(ShipOrders ship)
	{
		_company = null;
		_ship    = ship;
		_interface.ShowChosen(ship == null ? null : GameText.Get(184, ship.IsWarship ? 1 : 0, string.Empty).Trim());
	}

	/// <summary>Does what a key asks for.</summary>
	private void Do(string shortcut)
	{
		switch (shortcut)
		{
			case Shortcuts.Pause:     _interface.Paused = !_interface.Paused; return;
			case Shortcuts.Faster:    _interface.ChangeSpeed(1); return;
			case Shortcuts.Slower:    _interface.ChangeSpeed(-1); return;
			case Shortcuts.Undo:      _interface.AskUndo(); return;
			case Shortcuts.Save:      _interface.Open("save_game_dialog"); return;
			case Shortcuts.Load:      _interface.Open("load_game_dialog"); return;
			case Shortcuts.QuickSave: QuickSave(); return;
			case Shortcuts.QuickLoad: QuickLoad(); return;
			case Shortcuts.Picture:   TakePicture(); return;
			case Shortcuts.Screen:    Keep(GetViewport().GetTexture()?.GetImage(), "screen"); return;
			case Shortcuts.MinimapPicture: Keep(_interface.Minimap.Picture, "map"); return;
			case Shortcuts.FullScreen: GameWindow.Toggle(); return;
			case Shortcuts.Kingdom:   _interface.OpenKingdom(); return;
			case Shortcuts.TurnLeft:  TurnView(_terrain.Turn + 1); return;
			case Shortcuts.TurnRight: TurnView(_terrain.Turn - 1); return;
			case Shortcuts.North:     TurnView(0); return;
			case Shortcuts.Turn:      _builder.Turn(); return;
			case Shortcuts.Clone:     Clone(); return;
			case Shortcuts.Close:     CloseUnderMouse(); return;
			case Shortcuts.Grid:
				SettingsManager.Instance.ShowsGrid = !SettingsManager.Instance.ShowsGrid;
				SettingsManager.Instance.SaveSettings();
				return;
		}
		if (Shortcuts.Is(shortcut, Shortcuts.GoTo, out int number))
		{
			if (Game.BookmarkAt(number) is var (x, y)) _camera.MoveTo(_terrain.CenterOf(new Vector2(x, y)));
		}
		else if (Shortcuts.Is(shortcut, Shortcuts.Mark, out number))
		{
			var cell = _terrain.CellAt(_camera.Position);
			if (!Map.Contains(cell.X, cell.Y)) return;
			Game.SetBookmark(number, cell.X, cell.Y);
			_interface.Warn(GameText.Own("Bookmark {0} is here", number + 1));
		}
		else if (Shortcuts.Is(shortcut, Shortcuts.Overseer, out number)) _interface.Visit(number);
		else if (Shortcuts.Is(shortcut, Shortcuts.Category, out number)) _interface.SelectIfOpen(number);
		else if (Shortcuts.Is(shortcut, Shortcuts.Build, out number))
		{
			if (_life.Site.Allows(number)) _interface.Pick(number);
		}
		else if (_company != null || _ship != null) return; // for them the keys of the overlays are orders
		else if (shortcut == Shortcuts.LastOverlay) Show(_lastOverlay);
		else if (Shortcuts.Is(shortcut, Shortcuts.Overlay, out number)) Show(_life.View.Overlay == (Overlay)number ? Overlay.Normal : (Overlay)number);
	}

	private async void QuickSave()
	{
		bool isSaved = await CitySaves.QuickSave(Game);
		if (IsInstanceValid(this) && IsInsideTree()) _interface.Warn(isSaved ? GameText.Own("Game saved") : GameText.Own("The game could not be saved"));
	}

	private void QuickLoad()
	{
		Errands.Finish(); // it may still be on its way to the disk
		string path = CitySaves.QuickPath;
		if (!System.IO.File.Exists(path)) _interface.Warn(GameText.Own("There is no quick save"));
		else _interface.Ask(GameText.Own("Quick load"), GameText.Own("Go back to the last quick save?"), isYes =>
		{
			if (isYes) GameLauncher.Start(this, new LoadSave(path));
		});
	}

	private async void TakePicture()
	{
		if (_isStill) return;
		_isStill = true;
		_interface.Warn(GameText.Own("Taking a picture of the city..."));
		string path = await CityPicture.Take(this, _terrain.Bounds);
		if (!IsInstanceValid(this) || !IsInsideTree()) return;
		_isStill = false;
		TellPicture(path);
	}

	private async void Keep(Image picture, string name)
	{
		string path = picture == null ? null : await CityPicture.Save(picture, name);
		if (IsInstanceValid(this) && IsInsideTree()) TellPicture(path);
	}

	private void TellPicture(string path)
	{
		_interface.Warn(path == null ? GameText.Own("The picture could not be taken") : GameText.Own("Picture saved in {0}", path));
	}

	/// <summary>The cell of the city under the mouse, or null over the panels.</summary>
	private Vector2I? CellUnderMouse()
	{
		if (GetViewport().GuiGetHoveredControl() is not (null or CityHover)) return null;
		var cell = _terrain.CellUnder(_mouse);
		return Map.Contains(cell.X, cell.Y) ? cell : null;
	}

	private void Clone()
	{
		if (CellUnderMouse() is not { } at || _life.Commands.ToolAt(at.X, at.Y) is not { } tool) return;
		int category = tool == BuildTool.House ? BuildingMenu.Housing : tool == BuildTool.Road ? BuildingMenu.Roads : BuildingMenu.CategoryOf(tool.Kind.Type);
		if (category < 0) return;
		Choose((CompanyOrders)null);
		_interface.Hold(category);
		_builder.Tool = tool;
	}

	private void CloseUnderMouse()
	{
		if (CellUnderMouse() is not { } at || _life.Commands.IsClosedAt(at.X, at.Y) is not { } isClosed) return;
		CloseAt(at, !isClosed);
		_interface.Warn(isClosed ? GameText.Own("The building is enabled") : GameText.Own("The building is disabled"));
	}

	private void CloseAt(Vector2I at, bool isClosed)
	{
		_life.Commands.CloseAt(at.X, at.Y, isClosed);
		_terrain.Redraw(Map, _life.View.TakeOverlayChanges());
		ShowOverBuildings();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion) _mouse = motion.Position;
		if (Map == null || _interface.HasDialog) return;

		if (@event is InputEventKey { Pressed: true } key && Shortcuts.Find(key) is { } shortcut)
		{
			GetViewport().SetInputAsHandled();
			// Only the speed goes on changing while the key is held.
			if (!key.Echo || shortcut is Shortcuts.Faster or Shortcuts.Slower) Do(shortcut);
		}
		else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } click)
		{
			if (SettingsManager.Instance.DismissesWarnings) _interface.DismissWarnings();
			if (_company != null || _ship != null) Choose((CompanyOrders)null);
			else if (_interface.CloseMenu()) return;
			else if (_terrain.CellUnder(click.Position) is var cell && Map.Contains(cell.X, cell.Y))
				Inform(cell);
		}
		else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press)
		{
			if (Command(press.Position)) GetViewport().SetInputAsHandled();
		}
		else if (@event.IsActionPressed("ui_cancel"))
		{
			if (_builder.Cancel()) return;
			if (_company != null || _ship != null) Choose((CompanyOrders)null);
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
			_asked = company;
			_interface.Inform(company, () => _asked = null);
			Light();
		}
		else if (_life.Commands.ShipAt(cell.X, cell.Y) is { } ship) _interface.Inform(ship, () => Choose(ship));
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
