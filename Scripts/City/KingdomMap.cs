using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The map of the kingdom, with the cities to trade with. Time stops until it closes.</summary>
public partial class KingdomMap : Control
{
	private const int Texts = 47, Questions = 5, Regions = 196, NewRoute = 142, Money = 8;
	private const int OnTheRight = 2; // side of the name of a city
	private const float ScrollSpeed = 600, EdgeWidth = 3, PointGap = 8, NameGap = 3;
	private const int FirstQuotaMark = 2032, SmallQuota = 15, MediumQuota = 25;
	private const float TradedWidth = 130;

	/// <summary>The player wants to see the overseer of commerce.</summary>
	public event Action OverseerAsked;
	/// <summary>A route was paid for.</summary>
	public event Action RouteOpened;

	[Export] public Texture2D Point { get; set; }

	private SavedCity _city;
	private ScrollContainer _view;
	private Control _routes;
	private TradeCity? _chosen;

	public void Open(SavedCity city)
	{
		_city   = city;
		_view   = GetNode<ScrollContainer>("%View");
		_routes = GetNode<Control>("%Routes");
		_routes.Draw += DrawRoutes;
		foreach (var mark in city.Commerce.Marks) Add(mark);

		GetNode<BaseButton>("%Close").Pressed    += QueueFree;
		GetNode<BaseButton>("%Overseer").Pressed += () => OverseerAsked?.Invoke();
		GetNode<BaseButton>("%Overseer").TooltipText = Text(8);
		GetNode<BaseButton>("%Open").Pressed     += Ask;
		Show(null);
		Callable.From(ShowOurCity).CallDeferred(); // only once the size of the view is known
	}

	private void ShowOurCity()
	{
		if (_city.Commerce.Marks.Where(mark => mark.City?.Kind == CityKind.Ours).Select(mark => (MapMark?)mark).FirstOrDefault() is not { } ours) return;
		_view.ScrollHorizontal = (int)(ours.X - _view.Size.X / 2);
		_view.ScrollVertical   = (int)(ours.Y - _view.Size.Y / 2);
	}

	private void Add(MapMark mark)
	{
		var place = GetNode("%Marks");
		if (mark.City is not { } city)
		{
			place.AddChild(new Label { Text = GameText.Get(Regions, mark.Name, string.Empty), ThemeTypeVariation = "MapRegion", Position = new Vector2(mark.X, mark.Y) });
			return;
		}
		if (mark.Image is not { } image) return;
		var button = new TextureButton
		{
			Name          = $"City{city.Number}",
			TextureNormal = GD.Load<Texture2D>($"vfs://{image.Archive}.sg3/{image.Index}.png"),
			Position      = new Vector2(mark.X, mark.Y),
			FocusMode     = FocusModeEnum.None,
		};
		button.Pressed += () => Show(city);
		var name = new Label { Text = NameOf(city), ThemeTypeVariation = "MapCity", VerticalAlignment = VerticalAlignment.Center };
		button.AddChild(name);
		place.AddChild(button);
		name.SetAnchorsPreset(mark.NameSide == OnTheRight ? LayoutPreset.RightWide : LayoutPreset.LeftWide);
		name.GrowHorizontal = mark.NameSide == OnTheRight ? GrowDirection.End : GrowDirection.Begin;
		name.OffsetLeft = name.OffsetRight = mark.NameSide == OnTheRight ? NameGap : -NameGap;
	}

	/// <summary>A line of points along the way of each open route.</summary>
	private void DrawRoutes()
	{
		foreach (var city in _city.Commerce.Partners.Where(city => city.IsOpen))
		{
			var curve = new Curve2D { BakeInterval = PointGap };
			foreach (var (x, y) in _city.Commerce.PathOf(city)) curve.AddPoint(new Vector2(x, y));
			if (curve.PointCount < 2) continue;
			foreach (var at in curve.GetBakedPoints()) _routes.DrawTexture(Point, (at - Point.GetSize() / 2).Round());
		}
	}

	private void Show(TradeCity? chosen)
	{
		_chosen = chosen;
		var commerce = _city.Commerce;
		bool isPartner = chosen is { CanTrade: true }, isOpen = isPartner && chosen.Value.IsOpen;
		GetNode<Label>("%Name").Text = chosen is { } named ? NameOf(named) : string.Empty;
		GetNode<Label>("%About").Text = chosen is not { } city ? Text(9) : isPartner ? string.Empty : Text(city.Kind switch
		{
			CityKind.Ours     => 1,
			CityKind.Pharaoh  => 19,
			CityKind.Egyptian => 13,
			_                 => 0,
		});
		GetNode<CanvasItem>("%Offer").Visible  = isPartner && !isOpen;
		GetNode<CanvasItem>("%Trades").Visible = isOpen;
		if (!isPartner) return;

		var partner = chosen.Value;
		string side = isOpen ? "Done" : "Offered";
		foreach (var (list, title, trades) in new (string, int, Func<int, bool>)[] { ("%Sells", isOpen ? 11 : 5, partner.Sells), ("%Buys", isOpen ? 10 : 4, partner.Buys) })
		{
			GetNode<Label>($"{list}{side}Title").Text = Text(title);
			var place = GetNode($"{list}{side}");
			foreach (var old in place.GetChildren()) old.QueueFree();
			for (int resource = 1; resource < Commerce.Resources; resource++)
				if (trades(resource)) place.AddChild(isOpen ? Traded(partner, resource) : IconOf(partner, resource));
		}
		GetNode<Label>("%Cost").Text = $"{Numbers.Of(partner.Cost)}  {GameText.Get(Money, 0, "Debens")}  {Text(partner.IsBySea ? 7 : 6)}";

		Control Traded(TradeCity from, int resource)
		{
			var line = new HBoxContainer { CustomMinimumSize = new Vector2(TradedWidth, 20) };
			line.AddThemeConstantOverride("separation", -6);
			line.AddChild(IconOf(from, resource));
			line.AddChild(new Label
			{
				Text = $"{commerce.TradedWith(from, resource) * Commerce.Load} {Text(12)} {commerce.QuotaOf(from, resource) * Commerce.Load}",
				ThemeTypeVariation = "SmallLabel",
			});
			return line;
		}

		// The marks beside a resource tell how much of it the city trades.
		Control IconOf(TradeCity from, int resource)
		{
			int quota = commerce.QuotaOf(from, resource);
			var icon  = new HBoxContainer { TooltipText = CommerceReport.NameOf(resource) };
			icon.AddThemeConstantOverride("separation", 0);
			icon.AddChild(new TextureRect { Texture = CommerceReport.IconOf(resource), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
			icon.AddChild(new TextureRect
			{
				Texture     = GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{FirstQuotaMark + (quota > MediumQuota ? 2 : quota > SmallQuota ? 1 : 0)}.png"),
				StretchMode = TextureRect.StretchModeEnum.KeepCentered,
			});
			return icon;
		}
	}

	private void Ask()
	{
		if (_chosen is not { } city) return;
		int question = city.IsBySea ? 4 : 2;
		ConfirmDialog.Ask(this, GameText.Get(Questions, question, "Open trade route"), GameText.Get(Questions, question + 1, "Pay to open this trade route?"), () =>
		{
			if (!_city.Commerce.Open(city, _city)) return;
			_routes.QueueRedraw();
			Show(city);
			RouteOpened?.Invoke();
			ConfirmDialog.ShowNotice(this, GameText.Get(NewRoute, 0, "New trade route established."), GameText.Get(NewRoute, 1, string.Empty));
		});
	}

	public override void _Process(double delta)
	{
		var way   = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
		var mouse = GetLocalMousePosition();
		if (!SettingsManager.Instance.StaysAtEdge && GetWindow().HasFocus() && GetRect().Grow(1).HasPoint(mouse))
			way += new Vector2(Toward(mouse.X, Size.X), Toward(mouse.Y, Size.Y));
		if (way == Vector2.Zero) return;
		var step = way * ScrollSpeed * (float)delta;
		_view.ScrollHorizontal += Mathf.RoundToInt(step.X);
		_view.ScrollVertical   += Mathf.RoundToInt(step.Y);

		static float Toward(float at, float size) => at < EdgeWidth ? -1 : at >= size - EdgeWidth ? 1 : 0;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	private static string NameOf(TradeCity city) => CityNames.Of(city.Name);
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
