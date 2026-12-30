using System;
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
	private const int Tips          = 68;
	private const int FirstCategory = 20; // in the tooltip section

	private const int BarHeight = 30;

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
	public bool HasDialog => _windows.IsOpen || _messages.HasNews;

	/// <summary>Part of the window that shows the city. From the margins, because the panel position only changes after the window change is announced.</summary>
	public Rect2 CityArea => new(0, BarHeight, Size.X + Edge, Size.Y - BarHeight);

	private Control _panel, _smallPanel;
	private CityWindows _windows;
	private CityMessages _messages;
	private CityReports _reports;
	private CityLife _life;
	private SavedCity _city;
	private BuildMenu _buildMenu;
	private OverlayList _overlays;
	private CitySummary _summary;
	private TroopsPanel _troops;
	private bool _wasCollapsed; // before the troops needed the panel
	private CityStatus _status;
	private CityStatusLine _line;
	private Plaque _speed; // tells the speed that was just chosen
	private Func<int, bool> _isAllowed = _ => false;
	private Func<int, int> _priceOf = _ => 0;
	private TextureButton[][] _categories;

	public override void _Ready()
	{
		Minimap     = GetNode<MinimapView>("%Minimap");
		_panel      = GetNode<Control>("%Panel");
		_smallPanel = GetNode<Control>("%SmallPanel");
		_windows    = new CityWindows(GetNode<Control>("%Dialogs"));
		_messages   = new CityMessages(this, _windows);
		_messages.Visited       += cell => Visited?.Invoke(cell);
		_messages.OverseerAsked += Visit;
		_messages.SendAsked     += Dispatch;
		_reports    = new CityReports(_windows, _messages, () => Edge);
		_reports.Visited += cell => Visited?.Invoke(cell);
		_reports.Paid    += () => ShowFunds(_city.Funds);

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
		_troops.Refused += () => MilitaryReport.Refuse(_windows.Place, _life, isBySea: false);
		_troops.Closed  += () =>
		{
			CompanyChosen?.Invoke(null);
			if (_wasCollapsed) ShowPanel(false);
		};

		_status = GD.Load<PackedScene>("res://Ui/city_status.tscn").Instantiate<CityStatus>();
		AddChild(_status);
		MoveChild(_status, GetNode("%Funds").GetIndex()); // its boxes go under them
		_line = new CityStatusLine(this, _status);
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
		Resized += _line.Place;
		_line.Place();
		Resized += () => AreaChanged?.Invoke();
		var menus = new CityMenuBar(GetNode<MenuBar>("%Menus"), _windows);
		menus.NewGame          += () => NewGame?.Invoke();
		menus.Replay           += () => Replay?.Invoke();
		menus.DifficultyChosen += () => DifficultyChosen?.Invoke();
		menus.OverseerAsked    += Visit;
		SetUpCategories();

		OnPressed("%Collapse", 10, "Hide the Control Panel to see a wider playing area", () =>
		{
			CloseTroops();
			ShowPanel(false);
		});
		OnPressed("%Expand", 12, "Display the full Control Panel", () => ShowPanel(true));
		OnPressed("%OverlaysButton", 11, "Select a city overlay report", ToggleOverlays);
		OnPressed("%WorldMap", 42, "Go to the map of the world", OpenKingdom);
		OnPressed("%OverseersButton", 41, "Visit your overseers", _reports.VisitLast);
		OnPressed("%Undo", 32, "UNDO your last action (only available when icon is lit up)", () => Undo?.Invoke());
		OnPressed("%Messages", 33, "View messages", _messages.OpenList);
		OnPressed("%Trouble", 34, "Cycle through any recent trouble spots in the city", _messages.GoToTrouble);
		OnPressed("%Mission", 35, "Review your mission", () => MissionBriefing.Review(_windows.Place, _city));
		SetTip("%Minimap", 36, "Click on this overview map to move to distant parts of your city");
		SetTip("%Funds", 61, "Current city funds");
		SetTip("%Population", 62, "Current city population");
		SetTip("%Date", 63, "The current date!");
		SetTip("%Year", 63, "The current date!");
	}

	public void ShowStatus(int funds, int population, int month, int year) => _line.Show(funds, population, month, year);

	/// <summary>A debt is in another color.</summary>
	public void ShowFunds(int funds) => _line.ShowFunds(funds);

	/// <summary>Lights up or dims the undo button.</summary>
	public void AllowUndo(bool allowed) => GetNode<BaseButton>("%Undo").Disabled = !allowed;

	/// <summary>Warning at the top of the city, which goes away by itself.</summary>
	public void Warn(string text) => _messages.Warn(text);

	/// <summary>Sends away the banners that only say something, and not the messages that wait for a click or who waits for orders.</summary>
	public void DismissWarnings() => _messages.DismissWarnings();

	/// <summary>Names who waits for the player to choose where it goes, or nobody if it is null.</summary>
	public void ShowChosen(string name) => _messages.ShowChosen(name);

	/// <summary>Explains what is new in one of the first missions, when it starts.</summary>
	public void Introduce(int mission) => _messages.Introduce(mission);

	/// <summary>Explains what the mission has just allowed.</summary>
	public void Teach(Lesson lesson) => _messages.Teach(lesson);

	/// <summary>Tells that a building of this type was lost, or that its people died.</summary>
	public void Tell(Disaster disaster, int type, (int X, int Y) at, SavedCity city) => _messages.Tell(disaster, type, at, city);

	/// <summary>Tells what the scenario had happen. The news wait for one another.</summary>
	public void Tell(EventNews news) => _messages.Tell(news);

	/// <summary>Tells something with a message of the game, such as what a god did.</summary>
	public void Announce(int message) => _messages.Announce(message);

	/// <summary>The same, about something in a place of the city.</summary>
	public void Announce(int message, (int X, int Y)? at) => _messages.Announce(message, at);

	/// <summary>Tells that a request can be answered now.</summary>
	public void TellReady(ScenarioEvent request) => _messages.TellReady(request);

	/// <summary>Does something after the player reads the news that are waiting.</summary>
	public void AfterNews(Action next) => _messages.AfterNews(next);

	/// <summary>The lessons stay, to be read again.</summary>
	public void DeleteOldMessages() => _messages.DeleteOldMessages();

	public override void _Process(double delta) => _messages.OpenNext();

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
		_speed = _messages.ShowWarning($"{GameText.Get(45, 2, "Game speed")} {settings.GameSpeed}%");
	}

	private void Send(ScenarioEvent request) => ConfirmDialog.Ask(_windows.Place, GameText.Get(5, 6, "Pharaonic request"), GameText.Get(5, 7, "Dispatch goods?"), () => Dispatch(request));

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

	private void ShowPanel(bool full)
	{
		_panel.Visible      = full;
		_smallPanel.Visible = !full;
		PlaceBuildMenu();
		AreaChanged?.Invoke();
	}

	/// <summary>Where the panel that is open starts, from the right side of the window.</summary>
	private float Edge => (_panel.Visible ? _panel : _smallPanel).OffsetLeft;

	/// <summary>The menus stay beside whichever panel is open.</summary>
	private void PlaceBuildMenu()
	{
		float width = _buildMenu.OffsetRight - _buildMenu.OffsetLeft;
		float right = Edge;
		_buildMenu.OffsetRight = right - MenuGap;
		_buildMenu.OffsetLeft  = _buildMenu.OffsetRight - width;

		width = _overlays.OffsetRight - _overlays.OffsetLeft;
		(_overlays.OffsetLeft, _overlays.OffsetRight) = (right - width, right);
	}

	/// <summary>Opens the information panel over the city. Time stops until it closes.</summary>
	/// <param name="closing">For a workplace that the player may close: whether it is, and what does it.</param>
	public void Inform(Report report, Func<PersonReport, Texture2D> viewOf = null, Instructions instructions = null, Action<PersonReport> onMet = null, (bool IsClosed, Action<bool> Change)? closing = null) =>
		_reports.Inform(report, viewOf, instructions, onMet, closing);

	/// <summary>Opens the panel of a company over the city.</summary>
	public void Inform(CompanyOrders company, Action onClosed) => _reports.Inform(company, onClosed);

	/// <summary>Opens the panel of a ship over the city. The player may have to say where it goes.</summary>
	public void Inform(ShipOrders ship, Action onPlaceNeeded) => _reports.Inform(ship, onPlaceNeeded);

	/// <summary>Opens the report of an overseer, by its place in the menu.</summary>
	public void Visit(int overseer) => _reports.Visit(overseer);

	/// <summary>The map of the kingdom. The missions with nobody to trade with do not have it.</summary>
	public void OpenKingdom() => _reports.OpenKingdom();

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

	public void OpenVictory(Action onProceed) => _windows.Open<Control>("victory_dialog", dialog =>
	{
		dialog.GetNode<Label>("%Title").Text   = GameText.Get(62, 0, "Victory");
		dialog.GetNode<Label>("%Message").Text = GameText.Get(62, 2, "Click to proceed");
		dialog.GetNode<Button>("%Proceed").Text = GameText.Get(62, 3, "Proceed");
		dialog.GetNode<Button>("%Proceed").Pressed += onProceed;
	});

	/// <summary>The city the overseers report on.</summary>
	public void Report(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		_messages.Report(city, life);
		_reports.Report(city, life);
		_summary.Show(city, life);
		CloseTroops();
		_status.Show(city);
	}

	/// <summary>What the tutorial suggests doing now, by its line of the texts, or null.</summary>
	public void ShowHint(int? line)
	{
		var hint = GetNode<Plaque>("%Hint");
		hint.Text    = line is { } text ? GameText.Get(62, text, string.Empty) : string.Empty;
		hint.Visible = hint.Text != string.Empty;
	}

	/// <summary>A question about the city, that does nothing if the answer is no.</summary>
	public void Ask(string title, string message, Action<bool> answer) => ConfirmDialog.Ask(_windows.Place, title, message, () => answer(true), () => answer(false));

	/// <summary>Opens a window over the city, by the name of its scene.</summary>
	public void Open(string dialog) => _windows.Open<Control>(dialog);

	private void OnPressed(string path, int tip, string fallback, Action run)
	{
		SetTip(path, tip, fallback);
		GetNode<BaseButton>(path).Pressed += run;
	}

	private void SetTip(string path, int tip, string fallback) =>
		GetNode<Control>(path).TooltipText = GameText.Get(Tips, tip, fallback);
}
