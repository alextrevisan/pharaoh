using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The map of the kingdom, with the cities to trade with. Time stops until it closes.</summary>
public partial class KingdomMap : Control
{
	private const int Texts = 47, Questions = 5, Regions = 196, NewRoute = 142, Money = 8;
	private const int OnTheRight = 2; // side of the name of a city
	private const float ScrollSpeed = 600, EdgeWidth = 3, PointGap = 8, NameGap = 3;
	private const int TradedGap = -6;
	private const float TradedWidth = 130, DragStart = 4;
	private const float PulseSpeed = 55, PulseScale = 1.6f; // pixels in a second

	/// <summary>The player wants to see the overseer of commerce.</summary>
	public event Action OverseerAsked;
	/// <summary>A route was paid for.</summary>
	public event Action RouteOpened;

	[Export] public Texture2D Point { get; set; }
	/// <summary>Color of what goes along the routes.</summary>
	[Export] public Color Pulse { get; set; } = new(1, 0.35f, 0.2f);

	private static bool _isFolded; // as the player left the list

	private SavedCity _city;
	private CityLife _life;
	private KingdomCities _list;
	private ScrollContainer _view;
	private Control _routes;
	private TradeCity? _chosen;
	private Vector2? _pressedAt; // where the right button went down
	private bool _isDragging;
	private Vector2 _scroll;

	public void Open(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		_list   = GetNode<KingdomCities>("%List");
		_view   = GetNode<ScrollContainer>("%View");
		_routes = GetNode<Control>("%Routes");
		_routes.Draw += DrawRoutes;
		foreach (var mark in city.Commerce.Marks) Add(mark);

		GetNode<BaseButton>("%Close").Pressed    += QueueFree;
		GetNode<BaseButton>("%Overseer").Pressed += () => OverseerAsked?.Invoke();
		GetNode<BaseButton>("%Overseer").TooltipText = Text(8);
		GetNode<BaseButton>("%Open").Pressed     += () =>
		{
			if (_chosen is { } chosen) Ask(chosen);
		};
		if (SettingsManager.Instance.ListsPartners) SetUpList();
		if (SettingsManager.Instance.AnimatesRoutes) AnimateRoutes();
		Show(null);
		Callable.From(ShowOurCity).CallDeferred(); // only once the size of the view is known
	}

	private void SetUpList()
	{
		var fold = GetNode<Button>("%Fold");
		fold.Visible        = true;
		fold.ButtonPressed  = !_isFolded;
		_list.Visible       = !_isFolded;
		fold.Toggled       += on => (_list.Visible, _isFolded) = (on, !on);
		_list.CityChosen   += city =>
		{
			Show(city);
			Center(mark => mark.City?.Number == city.Number);
		};
		_list.RouteAsked   += Ask;
		_list.GoodAsked    += Visit;
		_list.Open(_city);
	}

	private void ShowOurCity() => Center(mark => mark.City?.Kind == CityKind.Ours);

	private void Center(Func<MapMark, bool> isIt)
	{
		if (_city.Commerce.Marks.Where(isIt).Select(mark => (MapMark?)mark).FirstOrDefault() is not { } mark) return;
		_view.ScrollHorizontal = (int)(mark.X - _view.Size.X / 2);
		_view.ScrollVertical   = (int)(mark.Y - _view.Size.Y / 2);
	}

	/// <summary>What the player wants done with a resource.</summary>
	private void Visit(int resource)
	{
		var dialog = GD.Load<PackedScene>("res://Ui/trade_dialog.tscn").Instantiate<TradeDialog>();
		AddChild(dialog);
		dialog.Open(resource, _city.Commerce, _life);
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
		foreach (var curve in OpenRoutes())
			foreach (var at in curve.GetBakedPoints()) _routes.DrawTexture(Point, (at - Point.GetSize() / 2).Round());
	}

	private IEnumerable<Curve2D> OpenRoutes()
	{
		foreach (var city in _city.Commerce.Partners.Where(city => city.IsOpen))
		{
			var curve = new Curve2D { BakeInterval = PointGap };
			foreach (var (x, y) in _city.Commerce.PathOf(city)) curve.AddPoint(new Vector2(x, y));
			if (curve.PointCount >= 2) yield return curve;
		}
	}

	/// <summary>A brighter point goes along each open route, over and over.</summary>
	private void AnimateRoutes()
	{
		foreach (var old in _routes.GetChildren()) old.QueueFree();
		foreach (var curve in OpenRoutes())
		{
			var path  = new Path2D { Curve = curve };
			var place = new PathFollow2D { Rotates = false };
			place.AddChild(new Sprite2D { Texture = Point, Scale = Vector2.One * PulseScale, SelfModulate = Pulse });
			path.AddChild(place);
			_routes.AddChild(path);
			place.CreateTween().SetLoops().TweenProperty(place, "progress_ratio", 1f, curve.GetBakedLength() / PulseSpeed).From(0f);
		}
	}

	private void Show(TradeCity? chosen)
	{
		_chosen = chosen;
		if (_list.Visible) _list.Mark(chosen?.Number);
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
				if (trades(resource)) place.AddChild(TradedGood.Create(commerce, partner, resource, TradedWidth, TradedGap, Visit));
		}
		GetNode<Label>("%Cost").Text = $"{Numbers.Of(partner.Cost)}  {GameText.Get(Money, 0, "Debens")}  {Text(partner.IsBySea ? 7 : 6)}";
	}

	private void Ask(TradeCity city)
	{
		int question = city.IsBySea ? 4 : 2;
		ConfirmDialog.Ask(this, GameText.Get(Questions, question, "Open trade route"), GameText.Get(Questions, question + 1, "Pay to open this trade route?"), () =>
		{
			if (!_city.Commerce.Open(city, _city)) return;
			_routes.QueueRedraw();
			if (SettingsManager.Instance.AnimatesRoutes) AnimateRoutes();
			Show(city);
			if (SettingsManager.Instance.ListsPartners) _list.Refresh();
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

	/// <summary>The right button closes the map, unless it dragged it. The middle one only drags.</summary>
	public override void _Input(InputEvent @event)
	{
		switch (@event)
		{
			case InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle, Pressed: true } button:
				_pressedAt  = button.Position;
				_isDragging = false;
				_scroll     = new Vector2(_view.ScrollHorizontal, _view.ScrollVertical);
				break;
			case InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle, Pressed: false } button when _pressedAt != null:
				_pressedAt = null;
				if (button.ButtonIndex == MouseButton.Right && !_isDragging) QueueFree();
				break;
			case InputEventMouseMotion motion when _pressedAt is { } start && CanDrag(motion.ButtonMask, start):
				var way = motion.Position - start;
				_isDragging |= way.Length() >= DragStart;
				if (!_isDragging) return;
				if (SettingsManager.Instance.DragsBackwards) way = -way;
				_view.ScrollHorizontal = (int)(_scroll.X - way.X);
				_view.ScrollVertical   = (int)(_scroll.Y - way.Y);
				break;
			default: return;
		}
		GetViewport().SetInputAsHandled();

		bool CanDrag(MouseButtonMask pressed, Vector2 at) => _view.GetGlobalRect().HasPoint(at)
			&& ((pressed & MouseButtonMask.Middle) != 0 || (pressed & MouseButtonMask.Right) != 0 && !SettingsManager.Instance.KeepsRightButton);
	}

	private static string NameOf(TradeCity city) => CityNames.Of(city.Name);
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
