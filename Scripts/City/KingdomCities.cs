using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The cities to trade with, in a list beside the map of the kingdom. The original does not have it.</summary>
public partial class KingdomCities : PanelContainer
{
	private const int Money = 8, Texts = 47, GoodGap = 2;
	private const float GoodWidth = 134;
	private enum Order { Name, Exports, Imports, Cost, Profit }
	private enum State { All, Open, Closed }
	private enum Way { All, Land, Water }
	private enum Side { Trades, Sells, Buys }

	/// <summary>How the player left the list, until the game closes.</summary>
	private static (Order Order, bool IsReversed, State State, Way Way, Side Side, int Good) _choice;

	/// <summary>The player wants to see the city on the map.</summary>
	public event Action<TradeCity> CityChosen;
	/// <summary>The player wants to pay for the route.</summary>
	public event Action<TradeCity> RouteAsked;
	/// <summary>The player wants to see what is done with a resource.</summary>
	public event Action<int> GoodAsked;

	[Export] public PackedScene Card { get; set; }

	private SavedCity _city;
	private int? _chosen;
	private int[] _goods;

	public void Open(SavedCity city)
	{
		_city  = city;
		_goods = Enumerable.Range(1, Commerce.Resources - 1).Where(good => city.Commerce.Partners.Any(each => each.Sells(good) || each.Buys(good))).ToArray();
		if (!_goods.Contains(_choice.Good)) _choice.Good = 0;

		var goods = GetNode<OptionButton>("%Good");
		goods.AddItem(GameText.Own("Any product"), 0);
		foreach (int good in _goods) goods.AddItem(CommerceReport.NameOf(good), good);

		SetUp("%Order", (int)_choice.Order, chosen => _choice.Order = (Order)chosen);
		SetUp("%State", (int)_choice.State, chosen => _choice.State = (State)chosen);
		SetUp("%Way", (int)_choice.Way, chosen => _choice.Way = (Way)chosen);
		SetUp("%Side", (int)_choice.Side, chosen => _choice.Side = (Side)chosen);
		SetUp("%Good", Array.IndexOf(_goods, _choice.Good) + 1, chosen => _choice.Good = chosen == 0 ? 0 : _goods[chosen - 1]);
		var reversed = GetNode<CheckBox>("%Reversed");
		reversed.ButtonPressed = _choice.IsReversed;
		reversed.Toggled += on =>
		{
			_choice.IsReversed = on;
			Refresh();
		};
		GetNode<BaseButton>("%Prices").Toggled += ShowPrices;
		WritePrices();
		ShowPrices(false);
		Refresh();
	}

	private void SetUp(string path, int chosen, Action<int> choose)
	{
		var button = GetNode<OptionButton>(path);
		button.Selected = chosen;
		button.ItemSelected += index =>
		{
			choose((int)index);
			Refresh();
		};
		DropList.Dress(button);
	}

	public void Refresh()
	{
		GetNode<Label>("%Funds").Text = $"{GameText.Get(6, 0, "Dn")} {Numbers.Of(_city.Funds)}";
		var place = GetNode("%Cities");
		foreach (var old in place.GetChildren())
		{
			place.RemoveChild(old);
			old.QueueFree();
		}
		var cities = _city.Commerce.Partners.Where(IsWanted).ToArray();
		foreach (var city in Sort(cities)) place.AddChild(CardOf(city));
		GetNode<CanvasItem>("%Nobody").Visible = cities.Length == 0;
		Mark(_chosen);
	}

	/// <summary>Tells which city is chosen on the map.</summary>
	public void Mark(int? number)
	{
		_chosen = number;
		foreach (var card in GetNode("%Cities").GetChildren().Cast<Control>())
		{
			bool isChosen = card.Name == $"City{number}";
			card.GetNode<Label>("%Name").ThemeTypeVariation = isChosen ? "YellowLabel" : "WhiteLabel";
			if (isChosen) Callable.From(() => Reveal(card)).CallDeferred(); // once the cards have their places
		}
	}

	private void Reveal(Control card)
	{
		if (IsInstanceValid(card) && card.IsInsideTree()) GetNode<ScrollContainer>("%Scroll").EnsureControlVisible(card);
	}

	private bool IsWanted(TradeCity city)
	{
		if (_choice.State != State.All && city.IsOpen != (_choice.State == State.Open)) return false;
		if (_choice.Way != Way.All && city.IsBySea != (_choice.Way == Way.Water)) return false;
		return Any(_choice.Side != Side.Buys, city.Sells) || Any(_choice.Side != Side.Sells, city.Buys);

		bool Any(bool matters, Func<int, bool> trades) => matters && (_choice.Good != 0 ? trades(_choice.Good) : _goods.Any(trades));
	}

	private IEnumerable<TradeCity> Sort(IEnumerable<TradeCity> cities)
	{
		var commerce = _city.Commerce;
		var byName   = cities.OrderBy(NameOf, StringComparer.CurrentCultureIgnoreCase);
		// The most of anything but the price comes first.
		var sorted = _choice.Order switch
		{
			Order.Exports => byName.OrderByDescending(city => commerce.ShareTraded(city, isExport: true)),
			Order.Imports => byName.OrderByDescending(city => commerce.ShareTraded(city, isExport: false)),
			Order.Cost    => byName.OrderBy(city => city.IsOpen).ThenBy(city => city.Cost),
			Order.Profit  => byName.OrderByDescending(commerce.ProfitWith),
			_             => byName,
		};
		return _choice.IsReversed ? sorted.Reverse() : sorted;
	}

	private Control CardOf(TradeCity city)
	{
		var card = Card.Instantiate<Control>();
		card.Name = $"City{city.Number}";
		card.GetNode<Label>("%Name").Text = NameOf(city);
		card.GetNode<Label>("%Way").Text  = city.IsBySea ? GameText.Own("By water") : GameText.Own("By land");
		card.GuiInput += @event =>
		{
			if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }) CityChosen?.Invoke(city);
		};
		Fill("%Sells", city.IsOpen ? 11 : 5, city.Sells);
		Fill("%Buys", city.IsOpen ? 10 : 4, city.Buys);

		var profit = card.GetNode<Label>("%Profit");
		int earned = city.IsOpen ? _city.Commerce.ProfitWith(city) : 0;
		profit.Visible = city.IsOpen;
		profit.Text    = GameText.Own("Profit this year: {0}", Numbers.Of(earned));
		profit.ThemeTypeVariation = earned < 0 ? "YellowLabel" : "WhiteLabel";

		var open = card.GetNode<Button>("%Open");
		open.Visible  = !city.IsOpen;
		open.Text     = $"Open route: {Numbers.Of(city.Cost)} {GameText.Get(Money, 0, "Debens")}";
		open.Pressed += () => RouteAsked?.Invoke(city);
		return card;

		void Fill(string path, int title, Func<int, bool> trades)
		{
			var goods = Enumerable.Range(1, Commerce.Resources - 1).Where(trades).ToArray();
			card.GetNode<Label>($"{path}Title").Text = Text(title);
			card.GetNode<CanvasItem>($"{path}Title").Visible = goods.Length > 0;
			foreach (int good in goods)
			{
				var item = TradedGood.Create(_city.Commerce, city, good, GoodWidth, GoodGap, asked => GoodAsked?.Invoke(asked));
				item.MouseEntered += () => Light(good);
				item.MouseExited  += () => Light(null);
				card.GetNode(path).AddChild(item);
			}
		}
	}

	/// <summary>Leaves only the same resource bright, wherever it is traded.</summary>
	private void Light(int? resource)
	{
		foreach (var good in GetNode("%Cities").GetChildren().SelectMany(card => card.GetNode("%Sells").GetChildren().Concat(card.GetNode("%Buys").GetChildren())).Cast<Control>())
			good.Modulate = resource == null || good.Name == $"Good{resource}" ? Colors.White : new Color(1, 1, 1, 0.4f);
	}

	private void ShowPrices(bool on)
	{
		GetNode<CanvasItem>("%PriceList").Visible = on;
		GetNode<CanvasItem>("%Choices").Visible   = !on;
		GetNode<CanvasItem>("%List").Visible      = !on;
	}

	private void WritePrices()
	{
		var place = GetNode("%PriceList");
		Add(string.Empty);
		Add(string.Empty, true);
		Add("Pay");
		Add("Receive");
		foreach (int good in _goods)
		{
			var (buyer, seller) = _city.Commerce.PriceOf(good);
			place.AddChild(new TextureRect { Texture = CommerceReport.IconOf(good), StretchMode = TextureRect.StretchModeEnum.KeepCentered });
			Add(CommerceReport.NameOf(good), true);
			Add(Numbers.Of(buyer));
			Add(Numbers.Of(seller));
		}

		void Add(string text, bool isName = false) => place.AddChild(new Label
		{
			Text = text,
			ThemeTypeVariation  = "WhiteLabel",
			SizeFlagsHorizontal = isName ? SizeFlags.ExpandFill : SizeFlags.Fill,
			HorizontalAlignment = isName ? HorizontalAlignment.Left : HorizontalAlignment.Right,
		});
	}

	private static string NameOf(TradeCity city) => CityNames.Of(city.Name);
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
