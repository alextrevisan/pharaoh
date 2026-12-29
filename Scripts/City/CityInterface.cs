using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>Top bar and side panel of the city.</summary>
public partial class CityInterface : Control
{
	private const float WideStatus = 800;

	private const int Tips          = 68;
	private const int FirstCategory = 20; // in the tooltip section

	private const int BarHeight = 30;

	private const float WarningSeconds = 8, AlertSeconds = 20;
	private const int MostAlerts = 5;
	private const int YearsOfMessages = 5;
	private const float MenuGap = 3;
	private const float PausedHeight = 70;

	public event Action NewGame;
	public event Action Replay;
	public event Action DifficultyChosen;
	public event Action Undo;
	/// <summary><see cref="Category"/> changed.</summary>
	public event Action CategoryChanged;
	/// <summary>Chose a building, by type.</summary>
	public event Action<int> BuildingPicked;
	public event Action<Overlay> OverlayPicked;
	/// <summary>The player wants to turn the view: how many quarters to the right, or null to see it from the north.</summary>
	public event Action<int?> TurnAsked;
	/// <summary>The panel or the window changed, and so did <see cref="CityArea"/>.</summary>
	public event Action AreaChanged;
	/// <summary>The player wants to see a cell of the city.</summary>
	public event Action<Vector2I> Visited;
	/// <summary>A company waits for orders from now on, or none if it is null.</summary>
	public event Action<CompanyOrders> CompanyChosen;

	/// <summary>Panel picture for each building category.</summary>
	[Export] public Texture2D[] Pictures { get; set; } = [];

	/// <summary>Chosen building category, or -1.</summary>
	public int Category { get; private set; } = -1;

	public MinimapView Minimap { get; private set; }

	/// <summary>Time is stopped, with the notice on screen.</summary>
	public bool Paused
	{
		get => GetNode<Control>("%Paused").Visible;
		set
		{
			if (value == Paused) return;
			GetNode<Control>("%Paused").Visible = value;
			_summary.IsPaused = value;
			// The notice pushes what is at the top of the city down.
			foreach (string path in new[] { "%Hint", "%Warnings" }) GetNode<Control>(path).Position += new Vector2(0, value ? PausedHeight : -PausedHeight);
		}
	}

	/// <summary>A window is open over the city, or about to be.</summary>
	public bool HasDialog => _dialogs.GetChildCount() > 0 || _news.Count > 0;

	/// <summary>Part of the window that shows the city.</summary>
	public Rect2 CityArea
	{
		get
		{
			var side = _panel.Visible ? _panel : _smallPanel;
			// From the margins, because the panel position only changes after the window change is announced.
			return new Rect2(0, BarHeight, Size.X + side.OffsetLeft, Size.Y - BarHeight);
		}
	}

	private Control _panel, _smallPanel, _dialogs;
	private readonly Queue<Action> _news = new();
	private CityLife _life;
	private Texture2D _quietMessages;
	private SavedCity _city;
	private Plaque _plaque; // of who waits for orders
	private int _lastOverseer = Overseers.Treasury;
	private int _nextTrouble; // in the list of trouble spots
	private Label _count; // how many messages, over their button
	private BuildMenu _buildMenu;
	private OverlayList _overlays;
	private CitySummary _summary;
	private TroopsPanel _troops;
	private bool _wasCollapsed; // before the troops needed the panel
	private CityStatus _status;
	private Plaque _speed; // tells the speed that was just chosen
	private Func<int, bool> _isAllowed = _ => false;
	private Func<int, int> _priceOf = _ => 0;
	private TextureButton[][] _categories;
	// Godot forgets a window that nobody has, and would load it again each time it opens.
	private readonly PackedScene[] _kept = new[] { "message_window", "confirm_dialog", "info_panel", "overseers" }.Select(name => GD.Load<PackedScene>($"res://Ui/{name}.tscn")).ToArray();

	public override void _Ready()
	{
		Minimap     = GetNode<MinimapView>("%Minimap");
		_panel      = GetNode<Control>("%Panel");
		_smallPanel = GetNode<Control>("%SmallPanel");
		_dialogs    = GetNode<Control>("%Dialogs");

		_buildMenu  = GetNode<BuildMenu>("%BuildMenu");
		_buildMenu.Picked += type => BuildingPicked?.Invoke(type);
		_overlays = GD.Load<PackedScene>("res://Ui/overlay_menu.tscn").Instantiate<OverlayList>();
		_buildMenu.AddSibling(_overlays);
		_overlays.Picked += overlay => OverlayPicked?.Invoke(overlay);

		_summary = GD.Load<PackedScene>("res://Ui/city_summary.tscn").Instantiate<CitySummary>();
		_panel.AddChild(_summary);
		_summary.OverseerAsked += Visit;
		_summary.SendAsked     += Send;
		_summary.PauseAsked    += () => Paused = !Paused;
		_summary.SpeedAsked    += ChangeSpeed;

		_troops = GD.Load<PackedScene>("res://Ui/troops_panel.tscn").Instantiate<TroopsPanel>();
		_panel.AddChild(_troops);
		_troops.Chosen  += company => CompanyChosen?.Invoke(company);
		_troops.Visited += cell => Visited?.Invoke(cell);
		_troops.Refused += () => MilitaryReport.Refuse(_dialogs, _life, isBySea: false);
		_troops.Closed  += () =>
		{
			CompanyChosen?.Invoke(null);
			if (_wasCollapsed) ShowPanel(false);
		};

		_status = GD.Load<PackedScene>("res://Ui/city_status.tscn").Instantiate<CityStatus>();
		AddChild(_status);
		MoveChild(_status, GetNode("%Funds").GetIndex()); // its boxes go under them
		_status.Originals = [.. new[] { "%Funds", "%Population" }.Select(path => GetNode<Label>(path))];
		_status.OverseerAsked += Visit;
		_summary.AreRatingsAbove = () => _status.HasRatings;
		_status.Room = () => [(GetNode<Control>("%Menus").GetRect().End.X, GetNode<Control>("%Funds").Position.X), (GetNode<Control>("%Population").GetRect().End.X, GetNode<Control>("Pyramid").Position.X)];
		var compass = GD.Load<PackedScene>("res://Ui/compass.tscn").Instantiate<Compass>();
		GetNode("Pyramid").AddChild(compass);
		compass.Asked += turns => TurnAsked?.Invoke(turns);
		foreach (var (path, overseer) in new[] { ("%Funds", Overseers.Treasury), ("%Population", Overseers.Population) })
			CityStatus.LeadTo(GetNode<Control>(path), () =>
			{
				if (SettingsManager.Instance.ShowsCityStatus) Visit(overseer);
			});

		GetNode<Label>("%Overlays").Text = GameText.Get(6, 4, "Overlays");
		GetNode<Label>("%PausedText").Text = GameText.Get(13, 2, "Game paused ('P' key continues)");
		PlaceBuildMenu();
		Resized += PlaceStatus;
		PlaceStatus();
		Resized += () => AreaChanged?.Invoke();
		SetUpMenus();
		SetUpCategories();

		OnPressed("%Collapse", 10, "Hide the Control Panel to see a wider playing area", () =>
		{
			CloseTroops();
			ShowPanel(false);
		});
		OnPressed("%Expand", 12, "Display the full Control Panel", () => ShowPanel(true));
		OnPressed("%OverlaysButton", 11, "Select a city overlay report", ToggleOverlays);
		OnPressed("%WorldMap", 42, "Go to the map of the world", OpenKingdom);
		OnPressed("%OverseersButton", 41, "Visit your overseers", () => Visit(_lastOverseer));
		OnPressed("%Undo", 32, "UNDO your last action (only available when icon is lit up)", () => Undo?.Invoke());
		OnPressed("%Messages", 33, "View messages", OpenMessages);
		OnPressed("%Trouble", 34, "Cycle through any recent trouble spots in the city", GoToTrouble);
		OnPressed("%Mission", 35, "Review your mission", () => MissionBriefing.Review(_dialogs, _city));
		SetTip("%Minimap", 36, "Click on this overview map to move to distant parts of your city");
		SetTip("%Funds", 61, "Current city funds");
		SetTip("%Population", 62, "Current city population");
		SetTip("%Date", 63, "The current date!");
		SetTip("%Year", 63, "The current date!");
	}

	public void ShowStatus(int funds, int population, int month, int year)
	{
		ShowFunds(funds);
		GetNode<Label>("%Population").Text = $"{GameText.Get(6, 1, "Pop")}{Gap}{Numbers.Of(population)}";
		GetNode<Label>("%Date").Text       = GameText.Get(25, month, string.Empty);
		GetNode<Label>("%Year").Text       = ScenarioText.Year(year).Replace(" ", IsNarrow ? "" : Language.Current == Language.English ? "  " : " ");
		_status.Refresh();
	}

	private bool IsNarrow => Size.X < WideStatus;
	/// <summary>Between a name and its number.</summary>
	private string Gap => IsNarrow ? " " : "   ";

	/// <summary>At the minimum width, everything sits closer together, so the date fits.</summary>
	private void PlaceStatus()
	{
		Place("%Funds", IsNarrow ? -70 : -17);
		Place("%Population", IsNarrow ? 46 : 133);
		foreach (string box in new[] { "%FundsBox", "%PopulationBox" }) _status.GetNode<Control>(box).Visible = !IsNarrow;
		var when = GetNode<HBoxContainer>("When");
		when.GrowHorizontal = GrowDirection.Begin; // dates are longer in some languages
		when.OffsetLeft = IsNarrow ? -144 : -140;
		when.AddThemeConstantOverride("separation", IsNarrow ? 0 : 11);

		void Place(string path, float left)
		{
			var label = GetNode<Label>(path);
			float width = label.OffsetRight - label.OffsetLeft;
			(label.OffsetLeft, label.OffsetRight) = (left, left + width);
		}
	}

	/// <summary>A debt is in another color.</summary>
	public void ShowFunds(int funds)
	{
		var label = GetNode<Label>("%Funds");
		label.Text               = $"{GameText.Get(6, 0, "Db")}{Gap}{Numbers.Of(funds)}";
		label.ThemeTypeVariation = funds < 0 ? "YellowLabel" : string.Empty;
		_status.ShowDebt();
	}

	/// <summary>Lights up or dims the undo button.</summary>
	public void AllowUndo(bool allowed) => GetNode<BaseButton>("%Undo").Disabled = !allowed;

	/// <summary>Warning at the top of the city, which goes away by itself.</summary>
	public void Warn(string text)
	{
		if (SettingsManager.Instance.ShowsWarnings) ShowWarning(text);
	}

	private Plaque ShowWarning(string text, float seconds = WarningSeconds)
	{
		var warning = GD.Load<PackedScene>("res://Ui/plaque.tscn").Instantiate<Plaque>();
		GetNode<Control>("%Warnings").AddChild(warning);
		warning.Text = text;
		warning.CreateTween().TweenCallback(Callable.From(warning.QueueFree)).SetDelay(seconds);
		return warning;
	}

	private readonly List<Plaque> _alerts = [];

	/// <summary>Sends away the banners that only say something, and not the messages that wait for a click or who waits for orders.</summary>
	public void DismissWarnings()
	{
		foreach (var plaque in GetNode("%Warnings").GetChildren().OfType<Plaque>())
			if (plaque != _plaque && !_alerts.Contains(plaque)) plaque.QueueFree();
	}

	/// <summary>The lessons stay, to be read again.</summary>
	public void DeleteOldMessages()
	{
		_city.Messages.DeleteOld(YearsOfMessages, message => MessageWindow.KindOf(message.Number) == TextKind.Lesson);
		ShowUnread();
	}

	/// <summary>Opens a message when nothing else is open or, if the player prefers, only says its title until they click on it.</summary>
	private void Offer(StoredMessage? message, Action open)
	{
		if (!SettingsManager.Instance.AlertsOnly || message is not { } kept || MessageWindow.TitleOf(kept, _city) is not { Length: > 0 } title)
		{
			_news.Enqueue(open);
			return;
		}
		_alerts.RemoveAll(each => !IsInstanceValid(each) || each.IsQueuedForDeletion());
		if (_alerts.Count == MostAlerts)
		{
			_alerts[0].QueueFree(); // it is still in the list of messages
			_alerts.RemoveAt(0);
		}
		var alert = ShowWarning(title.Trim(), AlertSeconds);
		_alerts.Add(alert);
		alert.MouseFilter             = MouseFilterEnum.Stop;
		alert.MouseDefaultCursorShape = CursorShape.PointingHand;
		alert.GuiInput += @event =>
		{
			if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } click) return;
			alert.AcceptEvent();
			if (alert.IsQueuedForDeletion()) return;
			alert.QueueFree();
			if (click.ButtonIndex == MouseButton.Left) _news.Enqueue(open);
		};
	}

	/// <summary>Makes time faster, or slower if there are fewer steps than none.</summary>
	public void ChangeSpeed(int steps)
	{
		var settings = SettingsManager.Instance;
		SetSpeed(settings.GameSpeed + steps * GameSpeed.Interval);
	}

	/// <summary>Time slows down for the player to see an attack. It never gets faster.</summary>
	public void SlowForAttack()
	{
		if (SettingsManager.Instance.GameSpeed > GameSpeed.UnderAttack) SetSpeed(GameSpeed.UnderAttack);
	}

	private void SetSpeed(int speed)
	{
		var settings = SettingsManager.Instance;
		settings.GameSpeed = speed;
		settings.SaveSettings();
		_summary.Refresh();
		if (_summary.IsVisibleInTree()) return;
		if (IsInstanceValid(_speed)) _speed.QueueFree();
		_speed = ShowWarning($"{GameText.Get(45, 2, "Game speed")} {settings.GameSpeed}%");
	}

	private void Send(ScenarioEvent request) => ConfirmDialog.Ask(_dialogs, GameText.Get(5, 6, "Pharaonic request"), GameText.Get(5, 7, "Dispatch goods?"), () => Dispatch(request));

	private void Dispatch(ScenarioEvent request)
	{
		// What was kept for this request may be used again, unless another one asks for it.
		if (_life.Commands.Answer(request) && request.Item != EventItems.Deben && _life.Records.Requests.All(each => each.Item != request.Item)) _city.Commerce.SetStockpiled(request.Item, false);
		_summary.Refresh();
	}

	private void ToggleOverlays()
	{
		bool isOpen = _overlays.Visible;
		Select(-1);
		_overlays.Visible = !isOpen;
	}

	/// <summary>The button has the name of the overlay that is on.</summary>
	public void ShowOverlay(Overlay overlay) =>
		GetNode<Label>("%Overlays").Text = overlay == Overlay.Normal ? GameText.Get(6, 4, "Overlays") : OverlayList.NameOf(overlay);

	/// <summary>Chooses the building category, or none with -1.</summary>
	public void Select(int category)
	{
		if (category >= 0) CloseTroops();
		Category = category;
		foreach (var panel in _categories)
			for (int i = 0; i < panel.Length; i++) panel[i].SetPressedNoSignal(i == category);
		// Without a category, the last picture stays.
		if (category >= 0 && category < Pictures.Length) GetNode<TextureRect>("%Picture").Texture = Pictures[category];
		if (category > BuildingMenu.ClearLand) _buildMenu.Open(BuildingMenu.For(category, _isAllowed), _priceOf);
		else _buildMenu.Close();
		_overlays.Hide();
		CategoryChanged?.Invoke();
	}

	/// <summary>Chooses a building without the menu, which stays closed.</summary>
	public void Pick(int type)
	{
		Hold(BuildingMenu.CategoryOf(type));
		BuildingPicked?.Invoke(type);
	}

	/// <summary>Chooses the category with its menu closed, as after picking something there.</summary>
	public void Hold(int category)
	{
		Select(category);
		_buildMenu.Close();
	}

	/// <summary>Opens the category, if the city may have anything of it now.</summary>
	public void SelectIfOpen(int category)
	{
		if (BuildingMenu.IsOpen(category, _isAllowed)) Select(category);
	}

	/// <summary>Undoes the last thing that was built, if it is still possible.</summary>
	public void AskUndo()
	{
		if (!GetNode<BaseButton>("%Undo").Disabled) Undo?.Invoke();
	}

	/// <summary>Closes the menu that is open and puts the tool away. False if there was nothing to close.</summary>
	public bool CloseMenu()
	{
		if (Category < 0 && !_overlays.Visible) return false;
		Select(-1);
		return true;
	}

	/// <summary>Tells which buildings the city may have now, and what they cost.</summary>
	public void Offer(Func<int, bool> isAllowed, Func<int, int> priceOf, int? godOfComplex = null)
	{
		(_isAllowed, _priceOf) = (isAllowed, priceOf);
		_buildMenu.GodOfComplex = godOfComplex ?? 0;
		foreach (var panel in _categories)
			for (int i = 0; i < panel.Length; i++) panel[i].Disabled = !BuildingMenu.IsOpen(i, isAllowed);
	}

	private void SetUpCategories()
	{
		string[] fallbacks =
		[
			"Build Housing", "Build Roads", "Clear Land", "Farming and Food Structures", "Industrial Structures",
			"Storage and Distribution Structures", "Entertainment Structures", "Religious Structures",
			"Education Structures", "Health and Sanitation Structures", "Municipal Structures", "Military Structures",
		];
		_categories = new[] { "%Categories", "%SmallCategories" }
			.Select(path => GetNode(path).GetChildren().Cast<TextureButton>().ToArray()).ToArray();
		foreach (var panel in _categories)
			for (int i = 0; i < panel.Length; i++)
			{
				int category = i;
				panel[i].TooltipText = GameText.Get(Tips, FirstCategory + i, fallbacks[i]);
				panel[i].Pressed    += () => Select(category);
			}
	}

	private const int NoText = int.MaxValue; // of the items that the original does not have

	private void SetUpMenus()
	{
		// Text section and items, in the order they appear.
		SetUpMenu("%File", 1, "File", 51, "Load, save, new game and exit",
			(1, "New game", () => NewGame?.Invoke()), (2, "Replay mission", () => Replay?.Invoke()),
			(3, "Load game", () => Open("load_game_dialog")), (4, "Save game", () => Open("save_game_dialog")),
			(6, "Delete game", () => LoadGameDialog.OpenToDelete(_dialogs)), (5, "Exit game", AskToQuit));
		SetUpMenu("%Options", 2, "Options", 52, "Sound and speed options",
			(1, "Display settings", () => Open("options_dialog")), (2, "Sound settings", () => Open("sound_options")),
			(3, "Speed settings", () => Open("speed_options")), (11, "Popup Messages", () => Open("popup_messages")), (7, "Cities - Egyptian", ToggleNames),
			(6, "Difficulty", ChooseDifficulty), (9, "Autosave - ON", ToggleAutosave), (4, "Pyramid Speedup - OFF", ToggleHelpOfGods),
			(NoText, "Hotkeys", () => Open("shortcuts_dialog")), (NoText, "Game settings", () => Open("game_settings")));
		SetUpMenu("%Help", 3, "Help", 53, "Access game help",
			(1, "Help", () => OpenHelp(HelpTopics.Contents)), (4, "Mouse help - FULL", ChangeMouseHelp), (6, "Warnings - ON", ToggleWarnings),
			(7, "About", () => OpenHelp(HelpTopics.About)));
		ShowChoices();
		string[] overseers =
		[
			"Overseer of the Workers", "Overseer of the Military", "Political Overseer", "Ratings Overseer",
			"Overseer of Commerce", "Overseer of the Granaries", "Overseer of Public Health", "Overseer of Learning",
			"Overseer of Diversions", "Overseer of the Temples", "Overseer of the Treasury", "Chief Overseer",
			"Overseer of Monuments",
		];
		SetUpMenu("%Overseers", 4, "Overseers", 54, "Go directly to specific overseer reports",
			overseers.Select((name, i) => (i + 1, name, (Action)(() => Visit(i)))).ToArray());
	}

	private void OpenHelp(int topic) => MessageWindow.Open(_dialogs, topic);

	private void ToggleNames()      => Choose(settings => settings.UsesClassicalNames = !settings.UsesClassicalNames);
	private void ToggleAutosave()   => Choose(settings => settings.Autosaves = !settings.Autosaves);
	private void ToggleHelpOfGods() => Choose(settings => settings.GodsMayBuild = !settings.GodsMayBuild);
	private void ToggleWarnings()   => Choose(settings => settings.ShowsWarnings = !settings.ShowsWarnings);
	private void ChangeMouseHelp()  => Choose(settings => settings.MouseHelp = settings.MouseHelp == MouseHelp.Full ? MouseHelp.Off : settings.MouseHelp + 1);

	private void Choose(Action<SettingsManager> change)
	{
		change(SettingsManager.Instance);
		SettingsManager.Instance.SaveSettings();
		ShowChoices();
	}

	/// <summary>The items of the menus that change something say how it is now.</summary>
	private void ShowChoices()
	{
		var settings = SettingsManager.Instance;
		Show("%Options", 4, 2, settings.UsesClassicalNames ? (8, "Cities - Classical") : (7, "Cities - Egyptian"));
		Show("%Options", 6, 2, settings.Autosaves ? (9, "Autosave - ON") : (10, "Autosave - OFF"));
		Show("%Options", 7, 2, settings.GodsMayBuild ? (5, "Pyramid Speedup - ON") : (4, "Pyramid Speedup - OFF"));
		Show("%Help", 1, 3, settings.MouseHelp switch
		{
			MouseHelp.Off  => (2, "Mouse help - OFF"),
			MouseHelp.Some => (3, "Mouse help - SOME"),
			_              => (4, "Mouse help - FULL"),
		});
		Show("%Help", 2, 3, settings.ShowsWarnings ? (6, "Warnings - ON") : (5, "Warnings - OFF"));

		void Show(string menu, int item, int section, (int Line, string Fallback) text) =>
			GetNode<PopupMenu>(menu).SetItemText(item, GameText.Get(section, text.Line, text.Fallback));
	}

	private void SetUpMenu(string path, int section, string title, int tip, string tipFallback,
		params (int Text, string Fallback, Action Run)[] items)
	{
		var menu = GetNode<PopupMenu>(path);
		var bar  = GetNode<MenuBar>("%Menus");
		bar.SetMenuTitle(menu.GetIndex(), GameText.Get(section, 0, title));
		bar.SetMenuTooltip(menu.GetIndex(), GameText.Get(Tips, tip, tipFallback));
		foreach (var item in items) menu.AddItem(GameText.Get(section, item.Text, item.Fallback));
		menu.IndexPressed += index => items[index].Run();
	}

	private void ShowPanel(bool full)
	{
		_panel.Visible      = full;
		_smallPanel.Visible = !full;
		PlaceBuildMenu();
		AreaChanged?.Invoke();
	}

	/// <summary>The menus stay beside whichever panel is open.</summary>
	private void PlaceBuildMenu()
	{
		float width = _buildMenu.OffsetRight - _buildMenu.OffsetLeft;
		float right = (_panel.Visible ? _panel : _smallPanel).OffsetLeft;
		_buildMenu.OffsetRight = right - MenuGap;
		_buildMenu.OffsetLeft  = _buildMenu.OffsetRight - width;

		width = _overlays.OffsetRight - _overlays.OffsetLeft;
		(_overlays.OffsetLeft, _overlays.OffsetRight) = (right - width, right);
	}

	/// <summary>Opens the information panel over the city. Time stops until it closes.</summary>
	/// <param name="closing">For a workplace that the player may close: whether it is, and what does it.</param>
	public void Inform(Report report, Func<PersonReport, Texture2D> viewOf = null, Instructions instructions = null, Action<PersonReport> onMet = null, (bool IsClosed, Action<bool> Change)? closing = null)
	{
		var panel = GD.Load<PackedScene>("res://Ui/info_panel.tscn").Instantiate<InfoPanel>();
		if (onMet != null) panel.Met += onMet;
		_dialogs.AddChild(panel);
		panel.OffsetRight = (_panel.Visible ? _panel : _smallPanel).OffsetLeft;
		panel.Open(report, viewOf, each => _city != null && Overseers.IsIn(each, _city));
		panel.HelpAsked += () => OpenHelp(report.Help);
		if (_city != null && report.IsFestivalSquare) panel.OfferFestival(_city, _life, () => ShowFunds(_city.Funds));
		if (_city != null && report.Vault != null) panel.OfferTaxes(_city.Accounts);
		if (_city != null && report.People.Count == 0) panel.OfferOverseers(report.Overseers.Select(each => (int)each).Where(each => Overseers.IsIn(each, _city)));
		panel.OverseerAsked += overseer =>
		{
			panel.QueueFree();
			Visit(overseer);
		};
		if (closing is { } offer && report.People.Count == 0) panel.OfferClosing(offer.IsClosed, offer.Change);
		if (report.Orders is not { } text || instructions == null) return;
		if (instructions.Users.Count > 0 && SettingsManager.Instance.StoresChooseUsers) panel.OfferUsers(instructions);
		panel.OfferOrders(text, onClosed =>
		{
			var orders = GD.Load<PackedScene>("res://Ui/orders_panel.tscn").Instantiate<OrdersPanel>();
			_dialogs.AddChild(orders);
			orders.OffsetRight = panel.OffsetRight;
			orders.Open(instructions);
			orders.TreeExited += onClosed;
		});
	}

	/// <summary>Opens the panel of a company over the city.</summary>
	public void Inform(CompanyOrders company, Action onClosed)
	{
		var panel = GD.Load<PackedScene>("res://Ui/company_panel.tscn").Instantiate<CompanyPanel>();
		_dialogs.AddChild(panel);
		panel.OffsetRight = (_panel.Visible ? _panel : _smallPanel).OffsetLeft;
		panel.HelpAsked  += () => OpenHelp(HelpTopics.Forts);
		panel.TreeExited += onClosed;
		panel.Open(_life, company);
	}

	/// <summary>Shows a company in the control panel, which comes up if it was hidden.</summary>
	public void ShowTroops(CompanyOrders company)
	{
		if (!_troops.Visible)
		{
			_wasCollapsed = !_panel.Visible;
			if (_wasCollapsed) ShowPanel(true);
		}
		_troops.Open(_life, company);
	}

	/// <summary>Gives the control panel back to the buildings.</summary>
	public void CloseTroops() => _troops.Close();

	/// <summary>Opens the panel of a ship over the city. The player may have to say where it goes.</summary>
	public void Inform(ShipOrders ship, Action onPlaceNeeded)
	{
		var panel = GD.Load<PackedScene>("res://Ui/ship_panel.tscn").Instantiate<ShipPanel>();
		_dialogs.AddChild(panel);
		panel.OffsetRight = (_panel.Visible ? _panel : _smallPanel).OffsetLeft;
		panel.Open(ship, onPlaceNeeded);
	}

	/// <summary>Names who waits for the player to choose where it goes, or nobody if it is null.</summary>
	public void ShowChosen(string name)
	{
		_plaque?.QueueFree();
		_plaque = null;
		if (name == null) return;
		_plaque = GD.Load<PackedScene>("res://Ui/plaque.tscn").Instantiate<Plaque>();
		GetNode<Control>("%Warnings").AddChild(_plaque);
		_plaque.Text = name;
	}

	/// <summary>Explains what is new in one of the first missions, when it starts.</summary>
	public void Introduce(int mission)
	{
		const int first = 249, second = 241, last = 8;
		if (mission is >= 0 and <= last) OpenLesson(mission == 0 ? first : second + mission - 1);
	}

	/// <summary>Explains what the mission has just allowed.</summary>
	public void Teach(Lesson lesson) => OpenLesson(lesson switch
	{
		Lesson.Gods  => 258,
		Lesson.Entertainment => 240,
		Lesson.Health => 250,
		Lesson.Industry => 259,
		Lesson.Beautification => 256,
		Lesson.Education => 254,
		Lesson.Trade => 260,
		Lesson.Monuments => 283,
		Lesson.Fire  => 252,
		Lesson.Food  => 239,
		Lesson.Water => 255,
		_            => 253,
	});

	/// <summary>Tells that a building of this type was lost, or that its people died.</summary>
	public void Tell(Disaster disaster, int type, (int X, int Y) at, SavedCity city)
	{
		int message = disaster switch
		{
			Disaster.Fire     => 111,
			Disaster.Collapse => 112,
			Disaster.Disease  => 326,
			Disaster.Plague   => 327,
			_                 => 328,
		};
		var kept = Keep(_city.Messages.Add(message, type, at));
		if (IsOnlyAtTop(Banner.For(message))) return;
		string date = DateOf(city), place = GameText.Get(28, type, string.Empty);
		if (disaster is Disaster.Fire or Disaster.Collapse)
		{
			if (SettingsManager.Instance.AlertsOnly) Offer(kept, Open);
			else if (!HasDialog) Open(); // one at a time, and the others are in the list
		}
		else Offer(kept, Open);

		void Open()
		{
			MarkRead(kept);
			var window = MessageWindow.Open(_dialogs, message);
			window.ShowEvent(date, place);
			AddLinks(window, kept);
		}
	}

	/// <summary>Tells what the scenario had happen. The news wait for one another.</summary>
	public void Tell(EventNews news)
	{
		string date = DateOf(_city);
		var kept = Keep(_city.Messages.Add(news, EventTexts.Phrases));
		if (news.Answers == GiftAnswer.None && IsOnlyAtTop(Banner.For(news))) return;
		Offer(news.Answers == GiftAnswer.None ? kept : null, () =>
		{
			MarkRead(kept);
			AddLinks(MessageWindow.OpenNews(_dialogs, MessageLog.NumberOf(news), EventTexts.TitleOf(news), date, EventTexts.TextOf(news), news.Answers, answer => _life.Commands.Answer(news.Event, answer)), kept);
		});
	}

	/// <summary>Tells something with a message of the game, such as what a god did.</summary>
	public void Announce(int message) => Announce(message, null);

	/// <summary>The same, about something in a place of the city.</summary>
	public void Announce(int message, (int X, int Y)? at) => Announce(message, at, 0);

	private void Announce(int message, (int X, int Y)? at, int request)
	{
		string date = DateOf(_city);
		var kept = Keep(_city.Messages.Add(message, request, at));
		if (IsOnlyAtTop(Banner.For(message))) return;
		Offer(kept, () =>
		{
			MarkRead(kept);
			// It may have been sent while the message waited to open.
			if (MessageLog.TellsReady(message) && kept is { } ready && _city.Messages.RequestOf(ready) is null) return;
			var window = MessageWindow.Open(_dialogs, message);
			window.ShowEvent(date, string.Empty);
			AddLinks(window, kept);
		});
	}

	private void OpenLesson(int message)
	{
		MarkRead(Keep(_city.Messages.Add(message)));
		MessageWindow.Open(_dialogs, message);
	}

	/// <summary>All the messages that came, to read them again.</summary>
	private void OpenMessages()
	{
		if (_city == null) return;
		MessageList.Open(_dialogs, _city, message =>
		{
			MarkRead(message);
			AddLinks(MessageWindow.Open(_dialogs, message, _city), message);
		}).TreeExited += ShowUnread;
	}

	private StoredMessage? Keep(StoredMessage? message)
	{
		ShowUnread();
		return message;
	}

	private void MarkRead(StoredMessage? message)
	{
		if (message is { } kept) kept.IsRead = true;
		ShowUnread();
	}

	private IReadOnlyList<(int X, int Y)> TroubleSpots => _city.Messages.Spots(message => MessageWindow.IsAboutPlace(message.Number));

	/// <summary>Each time, shows the next place where there was trouble since the last year.</summary>
	private void GoToTrouble()
	{
		if (_city == null) return;
		var spots = TroubleSpots;
		if (spots.Count == 0) return;
		if (_nextTrouble >= spots.Count) _nextTrouble = 0;
		var (x, y) = spots[_nextTrouble++];
		Visited?.Invoke(new Vector2I(x, y));
	}

	/// <summary>The message may lead to where it happened and to an overseer, and send what a request asks for.</summary>
	private void AddLinks(MessageWindow window, StoredMessage? message)
	{
		window.OverseerAsked += overseer =>
		{
			foreach (var dialog in _dialogs.GetChildren()) dialog.QueueFree();
			Visit(overseer);
		};
		if (SettingsManager.Instance.SendsFromMessages && message is { } about && _city.Messages.RequestOf(about) is { } request && _life.Records.CanAnswer(request))
			window.OfferToSend(request, () => Dispatch(request));
		if (message is not { } kept || !MessageWindow.IsAboutPlace(kept.Number) || _city.Messages.PlaceOf(kept) is null) return;
		window.OfferSite(() => _city.Messages.PlaceOf(kept) is { } at ? new Vector2I(at.X, at.Y) : null, cell =>
		{
			// The list of messages may be open under it.
			foreach (var dialog in _dialogs.GetChildren()) dialog.QueueFree();
			Visited?.Invoke(cell);
		});
	}

	/// <summary>The button stays lit while there are messages to read, and tells how many there are, read or not.</summary>
	private void ShowUnread()
	{
		if (!IsInsideTree()) return;
		var button = GetNode<TextureButton>("%Messages");
		_quietMessages ??= button.TextureNormal;
		button.TextureNormal = _city.Messages.HasUnread ? button.TextureHover : _quietMessages;
		if (_count == null)
		{
			_count = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
			button.AddChild(_count);
			_count.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			_count.AddThemeFontOverride("font", GD.Load<Font>("vfs://Pharaoh_Fonts.sg3/SmallShaded.fnt"));
		}
		int kept = _city.Messages.All.Count;
		(_count.Text, _count.Visible, button.Disabled) = (kept.ToString(), kept > 0, kept == 0);
		GetNode<BaseButton>("%Mission").Disabled = !_city.HasMission;
		GetNode<BaseButton>("%Trouble").Disabled = TroubleSpots.Count == 0;
	}

	/// <summary>Tells that a request can be answered now.</summary>
	public void TellReady(ScenarioEvent request)
	{
		if (request.Item == EventItems.Deben)
		{
			Announce(Banner.EnoughDeben, null, request.Number);
			return;
		}
		bool isOnlyAtTop = SettingsManager.Instance.OnlyAtTop.HasFlag(PopupKind.Compliance);
		Announce(Banner.EnoughGoods, null, request.Number);
		if (isOnlyAtTop) _life.Commands.Answer(request);
	}

	/// <summary>Whether the player has it said at the top of the city only, which this does.</summary>
	private bool IsOnlyAtTop(Banner? banner)
	{
		if (banner is not { } known || !SettingsManager.Instance.OnlyAtTop.HasFlag(known.Kind)) return false;
		Warn(GameText.Get(19, known.Line, string.Empty));
		return true;
	}

	private static string DateOf(SavedCity city) => $"{GameText.Get(25, city.CurrentMonth, string.Empty)}  {ScenarioText.Year(city.CurrentYear)}";

	public override void _Process(double delta)
	{
		if (_dialogs.GetChildCount() == 0 && _news.TryDequeue(out var open)) open();
	}

	/// <summary>Does something after the player reads the news that are waiting.</summary>
	public void AfterNews(Action next) => _news.Enqueue(next);

	public void OpenVictory(Action onProceed)
	{
		var dialog = GD.Load<PackedScene>("res://Ui/victory_dialog.tscn").Instantiate<Control>();
		dialog.GetNode<Label>("%Title").Text   = GameText.Get(62, 0, "Victory");
		dialog.GetNode<Label>("%Message").Text = GameText.Get(62, 2, "Click to proceed");
		dialog.GetNode<Button>("%Proceed").Text = GameText.Get(62, 3, "Proceed");
		dialog.GetNode<Button>("%Proceed").Pressed += onProceed;
		_dialogs.AddChild(dialog);
	}

	/// <summary>The city the overseers report on.</summary>
	public void Report(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		ShowUnread();
		_summary.Show(city, life);
		CloseTroops();
		_status.Show(city);
	}

	/// <summary>Opens the report of an overseer, by its place in the menu.</summary>
	public void Visit(int overseer)
	{
		if (_city == null)
		{
			NotAvailable();
			return;
		}
		if (!Overseers.IsIn(overseer, _city))
		{
			Warn(GameText.Get(19, 11, "Not available in this assignment!"));
			return;
		}
		var window = GD.Load<PackedScene>("res://Ui/overseers.tscn").Instantiate<Overseers>();
		_dialogs.AddChild(window);
		window.Changed += each => _lastOverseer = each;
		window.Paid    += () => ShowFunds(_city.Funds);
		window.HelpAsked += each => OpenHelp(HelpTopics.OfOverseer(each));
		window.Visited += cell =>
		{
			window.QueueFree();
			Visited?.Invoke(cell);
		};
		window.MapAsked += () =>
		{
			window.QueueFree();
			OpenKingdom();
		};
		window.Open(overseer, _city, _life);
	}

	/// <summary>The map of the kingdom. The missions with nobody to trade with do not have it.</summary>
	public void OpenKingdom()
	{
		if (_city == null || !_city.Permissions.CanTrade || !_city.Commerce.Partners.Any())
		{
			Warn(GameText.Get(19, 11, "Not available in this assignment!"));
			return;
		}
		var map = GD.Load<PackedScene>("res://Ui/kingdom_map.tscn").Instantiate<KingdomMap>();
		_dialogs.AddChild(map);
		map.RouteOpened   += () => ShowFunds(_city.Funds);
		map.OverseerAsked += () =>
		{
			map.QueueFree();
			Visit(Overseers.Commerce);
		};
		map.Open(_city, _life);
	}

	/// <summary>What the tutorial suggests doing now, by its line of the texts, or null.</summary>
	public void ShowHint(int? line)
	{
		var hint = GetNode<Plaque>("%Hint");
		hint.Text    = line is { } text ? GameText.Get(62, text, string.Empty) : string.Empty;
		hint.Visible = hint.Text != string.Empty;
	}

	private void AskToQuit() => ConfirmDialog.Ask(_dialogs, GameText.Get(5, 0, "Quit"),
		GameText.Get(5, 1, "Leave the Kingdom?"), () => GetTree().Quit());

	/// <summary>A question about the city, that does nothing if the answer is no.</summary>
	public void Ask(string title, string message, Action<bool> answer) => ConfirmDialog.Ask(_dialogs, title, message, () => answer(true), () => answer(false));

	private void NotAvailable() => ConfirmDialog.ShowNotice(_dialogs, GameText.Own("Not available yet"), GameText.Own("This part of the game does not exist yet."));

	/// <summary>Opens a window over the city, by the name of its scene.</summary>
	public void Open(string dialog) => _dialogs.AddChild(GD.Load<PackedScene>($"res://Ui/{dialog}.tscn").Instantiate());

	private void ChooseDifficulty()
	{
		Open("difficulty_options");
		_dialogs.GetChild<DifficultyOptions>(-1).Closed += () => DifficultyChosen?.Invoke();
	}

	private void OnPressed(string path, int tip, string fallback, Action run)
	{
		SetTip(path, tip, fallback);
		GetNode<BaseButton>(path).Pressed += run;
	}

	private void SetTip(string path, int tip, string fallback) =>
		GetNode<Control>(path).TooltipText = GameText.Get(Tips, tip, fallback);
}
