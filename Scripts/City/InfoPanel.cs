using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What there is in a cell of the city. The right button or the check mark closes it.</summary>
public partial class InfoPanel : Control
{
	private const int Resources = 23, FirstPortrait = 513, FirstGod = 222;
	private static readonly int[] PriestPortraits = [540, 627, 626, 628, 625]; // of each god

	// Whether the city has that overseer.
	private Func<int, bool> _isThere;
	private PersonReport _person;
	private IReadOnlyList<Saying> _sayings = [];

	public event Action HelpAsked;
	/// <summary>The player wants to see the overseer who knows more.</summary>
	public event Action<int> OverseerAsked;

	public override void _Ready()
	{
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GetNode<Button>("%More").Text     = Text(new GameTextLine(18, 7));
		GetNode<Button>("%More").Pressed += () => Say(_sayings.Skip(1).ToArray());
		GetNode<BaseButton>("%Help").Pressed  += () => HelpAsked?.Invoke();
	}

	/// <summary>Whoever is there is shown with a view of the city around them, if there is one.</summary>
	public void Open(Report report, Func<PersonReport, Texture2D> viewOf = null, Func<int, bool> isThere = null)
	{
		bool hasPeople = report.People.Count > 0;
		_isThere = isThere;
		GetNode<Label>("%Title").Text = hasPeople ? string.Empty : Text(report.Title);
		GetNode<TextureRect>("%Output").Texture = report.Output > 0 ? CommerceReport.IconOf(report.Output) : null;
		Fill("%Supplies", report.Supplies);
		foreach (var supply in GetNode("%Supplies").GetChildren())
		{
			((Control)supply).CustomMinimumSize = new Vector2(SupplyWidth, 0);
			((Control)supply).AddThemeConstantOverride("separation", 9);
			supply.GetNode<Label>("Words").AutowrapMode = TextServer.AutowrapMode.Off;
		}
		GetNode<Control>("%SupplyRow").Visible = report.Supplies.Count > 0;
		if (report.Supplies.Count > 0) GetNode<BoxContainer>("%Lines").Alignment = BoxContainer.AlignmentMode.Begin;
		bool hasVault = report.Vault != null;
		GetNode<Control>("%Vault").Visible = GetNode<Control>("%VaultSpace").Visible = hasVault;
		if (hasVault) GetNode<Label>("%Money").Text = Words(report.Vault);
		Fill("%Text", report.Text);
		if (report.Rows.Count > 0) Place(report.Rows);
		Fill("%Progress", report.Progress);
		Fill("%Below", report.Below);
		ShowStocks(report);

		GetNode<Control>("%Inset").Visible  = report.Inset.Count > 0 && !hasPeople;
		GetNode<Control>("%People").Visible = hasPeople;
		if (hasPeople) ShowPeople(report.People, viewOf);
		else Fill("%Lines", report.Inset);
		// Whoever works there has an icon, and nobody does on plain land.
		GetNode<Control>("%Worker").Visible = !report.IsLand;
		Arrange(report);
		if (!report.IsLand) return;
		foreach (var label in GetNode("%Lines").FindChildren("Words", "", true, false).Cast<Label>()) label.HorizontalAlignment = HorizontalAlignment.Center;
	}

	private const int TextLeft = 32, SecondLeft = 230, IconWidth = 28, FromRow = -3; // of the texts that have their own place

	/// <summary>Puts each of the texts in its own row, those of the same row side by side.</summary>
	private void Place(IReadOnlyList<int> rows)
	{
		var panel  = GetNode<PanelContainer>("%Panel").GetThemeStylebox("panel");
		var placed = GetNode<Control>("%Placed");
		var lines  = GetNode("%Text").GetChildren().Cast<HBoxContainer>().ToArray();
		for (int i = 0; i < lines.Length; i++)
		{
			lines[i].Reparent(placed);
			bool isSecond = i > 0 && rows[i] == rows[i - 1];
			lines[i].AddThemeConstantOverride("separation", 0);
			lines[i].Position = new Vector2(isSecond ? SecondLeft : TextLeft, rows[i] + FromRow) - panel.GetOffset();
			lines[i].Size     = new Vector2(GetNode<Control>("%Text").CustomMinimumSize.X, 0);
			var icon = lines[i].GetNode<TextureRect>("Icon");
			(icon.CustomMinimumSize, icon.SizeFlagsVertical, icon.StretchMode) = (new Vector2(IconWidth, 0), SizeFlags.ShrinkBegin, TextureRect.StretchModeEnum.Keep);
			var words = lines[i].GetNode<Label>("Words");
			words.SizeFlagsVertical = SizeFlags.ShrinkBegin;
			words.CustomMinimumSize = new Vector2(GetNode<Control>("%Text").CustomMinimumSize.X - (icon.Visible ? IconWidth : 0), 0); // or it breaks into many lines first
		}
		GetNode<Control>("%Text").Visible = false;
	}

	private const int LandInset = 190, HouseInset = 160, WorkInset = 64, SupplyInset = 96, SupplyWidth = 224;
	private const int AboveBazaar = 124, BazaarInset = 80, ShelfWidth = 110, ShelfIcon = 32, ShelfHeight = 20;
	private const int AboveHouse = 142, AboveWork = 132, AboveTemple = 52, UnderTexts = 15; // from the edges of the panel

	/// <summary>The inset is always in the same place, whatever the length of the texts.</summary>
	private void Arrange(Report report)
	{
		bool isHouse = report.Stocks.Count > 0 && !report.NamesStocks && !report.IsBazaar && report.Output == 0;
		GetNode<Control>("%Above").CustomMinimumSize = new Vector2(0, report.IsLand ? 0 : report.God != null ? AboveTemple : isHouse ? AboveHouse : AboveWork);
		GetNode<Control>("%Inset").CustomMinimumSize = new Vector2(0, report.IsLand ? LandInset : isHouse ? HouseInset : report.Supplies.Count > 0 ? SupplyInset : WorkInset);
		if (report.IsBazaar) ArrangeBazaar();
		var god = GetNode<TextureRect>("%God");
		god.Visible = report.God != null;
		if (report.God is { } who) god.Texture = GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{FirstGod + who}.png");
		var below = GetNode<Control>("%Below");
		below.CustomMinimumSize = new Vector2(below.CustomMinimumSize.X, report.BelowFrom - UnderTexts);
		if (report.HasNameBelow) below.AddThemeConstantOverride("separation", 9);
		if (report.Vault != null) GetNode<Control>("%Above").AddThemeConstantOverride("separation", 0);
		if (report.IsSpaced)
		{
			GetNode<Control>("%Above").AddThemeConstantOverride("separation", 0);
			GetNode<Control>("%Text").AddThemeConstantOverride("separation", -1);
		}
		// How much is ready comes first, a little apart.
		if (report.Output > 0)
		{
			GetNode<Control>("%Above").AddThemeConstantOverride("separation", 0);
			GetNode<Control>("%Text").AddThemeConstantOverride("separation", 6);
		}
		if (isHouse)
		{
			GetNode<Control>("%Above").AddThemeConstantOverride("separation", 0);
			GetNode<Control>("%Lines").AddThemeConstantOverride("separation", 0);
			GetNode<BoxContainer>("%Lines").Alignment = BoxContainer.AlignmentMode.Begin;
			PutInsetBack();
			(GetNode<Control>("%Worker").Visible, GetNode<Control>("%Occupant").Visible) = (false, true);
		}
		if (report.IsLand) PutInsetBack();
		var panel = GetNode<Control>("%Panel");
		panel.CustomMinimumSize = new Vector2(panel.CustomMinimumSize.X, report.Height);
		(panel.OffsetTop, panel.OffsetBottom) = (-report.Height / 2f, report.Height / 2f);
	}

	/// <summary>Only who works there stands apart from the side of the inset.</summary>
	private void PutInsetBack()
	{
		foreach (string side in new[] { "margin_left", "margin_right" }) GetNode<Control>("%Workers").AddThemeConstantOverride(side, 0);
		GetNode<Control>("%Workers/Columns").AddThemeConstantOverride("separation", 4);
	}

	/// <summary>Four columns, those of the foods over those of the goods, which are always right above the inset.</summary>
	private void ArrangeBazaar()
	{
		GetNode<Control>("%Above").CustomMinimumSize = new Vector2(0, AboveBazaar);
		GetNode<Control>("%Inset").CustomMinimumSize = new Vector2(0, BazaarInset);
		var stocks = GetNode<BoxContainer>("%Stocks");
		stocks.SizeFlagsVertical = SizeFlags.ShrinkEnd | SizeFlags.Expand;
		stocks.AddThemeConstantOverride("separation", 0);
		foreach (var row in stocks.GetChildren().Cast<HBoxContainer>())
		{
			row.CustomMinimumSize = new Vector2(0, ShelfHeight);
			row.AddThemeConstantOverride("separation", 0);
			foreach (var stock in row.GetChildren().Cast<HBoxContainer>())
			{
				stock.CustomMinimumSize = new Vector2(stock.GetIndex() < row.GetChildCount() - 1 ? ShelfWidth : 0, 0);
				stock.AddThemeConstantOverride("separation", 0);
				var icon = stock.GetNode<TextureRect>("Icon");
				icon.CustomMinimumSize = new Vector2(ShelfIcon, 0);
				icon.StretchMode       = TextureRect.StretchModeEnum.Keep;
			}
		}
	}

	/// <summary>A button for each overseer who knows more about it.</summary>
	public void OfferOverseers(IEnumerable<int> overseers)
	{
		var list = GetNode("%Overseers");
		foreach (var old in list.GetChildren()) old.QueueFree();
		foreach (int overseer in overseers)
		{
			var button = new TextureButton
			{
				TextureNormal = OverseerNote.IconOf(overseer, 0), TextureHover = OverseerNote.IconOf(overseer, 1), TexturePressed = OverseerNote.IconOf(overseer, 2),
				FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter,
			};
			button.Pressed += () => OverseerAsked?.Invoke(overseer);
			list.AddChild(button);
		}
	}

	/// <summary>The places that keep the money tell the tax rate, and the player may change it there.</summary>
	public void OfferTaxes(Accounts accounts)
	{
		ShowRate();
		GetNode<BaseButton>("%Lower").Pressed += () => Change(-1);
		GetNode<BaseButton>("%Raise").Pressed += () => Change(1);

		void Change(int by)
		{
			accounts.TaxRate += by;
			ShowRate();
		}

		void ShowRate() => GetNode<Label>("%Rate").Text = $"{GameText.Get(60, 1, "Tax rate of")}  {accounts.TaxRate}%";
	}

	/// <summary>The festival square tells about the festivals, and the player may hold one there.</summary>
	public void OfferFestival(SavedCity city, CityLife life, Action onPaid)
	{
		var festival = GetNode<FestivalBox>("%Festival");
		festival.Visible = true;
		festival.Paid   += onPaid;
		festival.Open(city, life, GetNode<Control>("%Windows"), isOverCity: true);
	}

	/// <summary>Offers the special orders of the building. This panel waits while the player gives them.</summary>
	public void OfferOrders(GameTextLine text, Action<Action> open)
	{
		var button = GetNode<Button>("%Orders");
		button.Text       = Text(text);
		button.Visible    = true;
		button.Pressed   += () =>
		{
			Wait(true);
			open(() => Wait(false));
		};
	}

	private const int UsersHeight = 44;

	/// <summary>A button for each of those who use the store, with a cross on those whom the player keeps out.</summary>
	public void OfferUsers(Instructions instructions)
	{
		var orders  = instructions.Orders;
		var all     = instructions.Users.Aggregate((some, user) => some | user);
		var buttons = GetNode("%Users/List").GetChildren().OfType<Button>().Where(button => button.ToggleMode).ToDictionary(button => Enum.Parse<StoreUsers>(button.Name));
		var everyone = GetNode<Button>("%Users/List/Everyone");
		foreach (var (user, button) in buttons)
		{
			button.Visible  = instructions.Users.Contains(user);
			button.Pressed += () => Change(orders.Barred ^ user);
		}
		everyone.Pressed += () => Change(IsClosed() ? orders.Barred & ~all : orders.Barred | all);
		Refresh();
		GetNode<Control>("%Users").Visible = true;

		var panel = GetNode<Control>("%Panel");
		panel.CustomMinimumSize += new Vector2(0, UsersHeight);
		(panel.OffsetTop, panel.OffsetBottom) = (panel.OffsetTop - UsersHeight / 2f, panel.OffsetBottom + UsersHeight / 2f);

		bool IsClosed() => (orders.Barred & all) == all;

		void Change(StoreUsers barred)
		{
			orders.Barred = barred;
			Refresh();
		}

		void Refresh()
		{
			foreach (var (user, button) in buttons)
			{
				bool isBarred = (orders.Barred & user) != 0;
				button.SetPressedNoSignal(isBarred);
				button.GetNode<Control>("Barred").Visible = isBarred;
			}
			everyone.GetNode<Control>("Close").Visible = !IsClosed();
			everyone.GetNode<Control>("Open").Visible  = IsClosed();
		}
	}

	/// <summary>Lets the player close the building without demolishing it, and open it again.</summary>
	public void OfferClosing(bool isClosed, Action<bool> onChanged)
	{
		var button = GetNode<Button>("%Closing");
		button.Visible = true;
		Name();
		button.Pressed += () =>
		{
			isClosed = !isClosed;
			Name();
			onChanged(isClosed);
		};

		void Name() => button.Text = isClosed ? GameText.Own("Enable") : GameText.Own("Disable");
	}

	private void Wait(bool isWaiting)
	{
		if (!IsInstanceValid(this)) return;
		Visible = !isWaiting;
		SetProcessInput(!isWaiting);
	}

	private void Fill(string path, IEnumerable<ReportLine> lines)
	{
		var list = GetNode<Control>(path);
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		foreach (var line in lines)
		{
			var row = (Control)GetNode("%Line").Duplicate();
			row.GetNode<TextureRect>("Icon").Texture = line.Resource > 0 ? CommerceReport.IconOf(line.Resource) : null;
			row.GetNode<Control>("Icon").Visible     = line.Resource > 0;
			row.GetNode<Label>("Words").Text = Words(line);
			row.Visible = true;
			list.AddChild(row);
		}
		list.Visible = list.GetChildCount() > 0;
	}

	private void ShowStocks(Report report)
	{
		var list = GetNode<Control>("%Stocks");
		foreach (var stocks in report.Stocks)
		{
			var row = new HBoxContainer();
			foreach (var (resource, amount) in stocks)
			{
				var stock = (Control)GetNode("%Stock").Duplicate();
				stock.GetNode<TextureRect>("Icon").Texture = CommerceReport.IconOf(resource);
				stock.GetNode<Label>("Amount").Text = report.NamesStocks ? $"{amount} {Text(new GameTextLine(Resources, resource))}" : amount.ToString();
				stock.Visible = true;
				row.AddChild(stock);
			}
			list.AddChild(row);
		}
		list.Visible = report.Stocks.Count > 0;
	}

	private void ShowPeople(IReadOnlyList<PersonReport> people, Func<PersonReport, Texture2D> viewOf)
	{
		var group = new ButtonGroup();
		foreach (var person in people)
		{
			var button = (TextureButton)GetNode("%View").Duplicate();
			button.TextureNormal = viewOf?.Invoke(person);
			button.ButtonGroup   = group;
			button.Visible       = true;
			button.Toggled += isChosen =>
			{
				button.GetNode<ReferenceRect>("Chosen").Visible = isChosen;
				if (isChosen) ShowPerson(person);
			};
			GetNode("%Views").AddChild(button);
		}
		GetNode("%Views").GetChildren().OfType<TextureButton>().First(button => button.Visible).ButtonPressed = true;
	}

	/// <summary>The player looks at someone, who may be heard.</summary>
	public event Action<PersonReport> Met;

	private void ShowPerson(PersonReport person)
	{
		GetNode<TextureRect>("%Portrait").Texture = GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{(person.God is { } god ? PriestPortraits[god] : FirstPortrait + person.Type)}.png");
		var name = GetNode<Label>("%Name");
		name.Text    = person.Name is { } line ? Text(line) : string.Empty;
		name.Visible = person.Name != null;
		_person = person;
		Say(person.Sayings);
		Met?.Invoke(person);
	}

	public override void _ExitTree() => SoundManager.Instance.StopSpeech();

	/// <summary>The first thing that they say. The others wait until the player wants to know more.</summary>
	private void Say(IReadOnlyList<Saying> sayings)
	{
		_sayings = sayings;
		SoundManager.Instance.StopSpeech();
		if (sayings.Count > 0 && CitySounds.VoiceOf(sayings[0].Text) is { } voice) SoundManager.Instance.PlaySpeech(voice, false);
		Fill("%About", _person.Lines.Concat(sayings.Take(1).Select(saying => new ReportLine(saying.Text))));
		GetNode<Button>("%More").Visible = sayings.Count > 1;
		OfferOverseers(sayings.Take(1).Where(saying => saying.Expert is { } expert && _isThere?.Invoke((int)expert) == true).Select(saying => (int)saying.Expert));
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	private static string Words(ReportLine line) => line.Values.Aggregate(Join(line.Parts), (text, value) => text.Replace($"[{value.Key}]", Join(value.Value)));
	private static string Join(IEnumerable<object> parts) => string.Join(" ", parts.Select(part => part is GameTextLine words ? Text(words) : part.ToString()));
	private static string Text(GameTextLine line) => GameText.Get(line.Section, line.Line, string.Empty).Trim();
}
