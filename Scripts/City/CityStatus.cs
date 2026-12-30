using System;
using System.Linq;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// More about the city in the bar at the top, which the original does not have there: the ratings on one side of the funds and
/// the population, and the health of the city and the savings of the family on the other. A click leads to the overseer.
/// </summary>
public partial class CityStatus : Control
{
	private const int RatingNames = 53; // text section
	private const int Healthy = 75, Sick = 25;
	private const float Margin = 8;

	[Export] public Color Good { get; set; }
	[Export] public Color Usual { get; set; }
	[Export] public Color Low { get; set; }
	[Export] public Color Bad { get; set; }

	/// <summary>By its place in the menu.</summary>
	public event Action<int> OverseerAsked;

	/// <summary>The space at each side, between what the original has in the bar.</summary>
	public Func<(float Left, float Right)[]> Room { private get; set; }

	/// <summary>The labels that the bar has in the original. With the option, they are light and in a box, to tell them from the menus.</summary>
	public Label[] Originals { private get; set; } = [];

	private SavedCity _city;
	private bool? _isDressed;
	private string _usualTip; // of the population

	/// <summary>The ratings are in the bar now: the player wants them there, and they fit.</summary>
	public bool HasRatings => Visible && GetNode<Control>("%Ratings").Visible;

	public override void _Ready()
	{
		foreach (string rating in new[] { "%Culture", "%Prosperity", "%Monument" }) SetUp(rating, Overseers.Ratings);
		SetUp("%Kingdom", Overseers.Political);
		SetUp("%Savings", Overseers.Political);
		SetUp("%Health", Overseers.Health);
		GetNode<Timer>("%Clock").Timeout += Refresh;
	}

	private void SetUp(string path, int overseer) => LeadTo(GetNode<Control>(path), () => OverseerAsked?.Invoke(overseer));

	/// <summary>Runs it when the left button is pressed there.</summary>
	public static void LeadTo(Control control, Action run) => control.GuiInput += @event =>
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
		control.AcceptEvent();
		run();
	};

	public void Show(SavedCity city)
	{
		_city = city;
		Refresh();
	}

	public void Refresh()
	{
		Visible = _city != null && SettingsManager.Instance.ShowsCityStatus;
		Dress();
		if (!Visible) return;
		TellPopulation();
		Write(hasNames: true);
		foreach (var (side, room) in new[] { "%Ratings", "%Others" }.Select(path => GetNode<Control>(path)).Zip(Room()))
		{
			float space = room.Right - room.Left - Margin * 2;
			if (side.GetCombinedMinimumSize().X > space) Write(hasNames: false, side);
			var size = side.GetCombinedMinimumSize();
			side.Visible  = size.X <= space;
			side.Size     = new Vector2(size.X, side.Size.Y);
			side.Position = new Vector2(room.Left + (room.Right - room.Left - size.X) / 2, side.Position.Y);
		}
	}

	private void Dress()
	{
		if (_isDressed == Visible) return;
		_isDressed = Visible;
		foreach (var label in Originals)
		{
			label.HorizontalAlignment = Visible ? HorizontalAlignment.Center : HorizontalAlignment.Left;
			if (Visible) label.AddThemeFontOverride("font", GetThemeFont("font", "WhiteLabel"));
			else label.RemoveThemeFontOverride("font");
		}
		ShowDebt();
		if (Originals.Length < 2) return;
		if (Visible) _usualTip = Originals[1].TooltipText;
		else if (_usualTip != null) Originals[1].TooltipText = _usualTip;
	}

	/// <summary>How many people there should be, and how many more may come.</summary>
	private void TellPopulation()
	{
		if (Originals.Length < 2) return;
		int needed = _city.Scenario.OpenPlay ? 0 : _city.Scenario.Population ?? 0;
		Originals[1].TooltipText = $"{_usualTip}{(needed > 0 ? "\n" + GameText.Own("Needed: {0}", Numbers.Of(needed)) : string.Empty)}\n{GameText.Own("Room for {0}", Numbers.Of(_city.People.Room))}";
	}

	/// <summary>In the box, a debt is red.</summary>
	public void ShowDebt()
	{
		if (Originals.Length > 0) Originals[0].SelfModulate = Visible && _city?.Funds < 0 ? Bad : Colors.White;
	}

	/// <summary>All of them, or those of one side.</summary>
	private void Write(bool hasNames, Control side = null)
	{
		var goals = _city.Scenario;
		Rate("%Culture", 1, "Culture", _city.Ratings.Culture, goals.Culture);
		Rate("%Prosperity", 2, "Prosperity", _city.Ratings.Prosperity, goals.Prosperity);
		Rate("%Monument", 3, "Monument", _city.Ratings.Monument, goals.Monument);
		Rate("%Kingdom", 4, "Kingdom", _city.Ratings.Kingdom, goals.Kingdom);
		Fill("%Health", GameText.Own("Health"), $"{_city.Ratings.Health}", _city.Ratings.Health > Healthy ? Good : _city.Ratings.Health < Sick ? Bad : Usual, 0);
		var family = _city.Family;
		var (color, gift) = family.CanSend(GiftSize.Lavish) ? (Good, GameText.Own("Enough for a lavish gift")) : family.CanSend(GiftSize.Generous) ? (Usual, GameText.Own("Enough for a generous gift"))
			: family.CanSend(GiftSize.Modest) ? (Low, GameText.Own("Enough for a modest gift")) : (Bad, GameText.Own("Not enough for a gift"));
		Fill("%Savings", GameText.Own("Savings"), Numbers.Of(family.Savings), color, 0, $"\n{gift}");

		void Rate(string path, int line, string fallback, int value, int? goal)
		{
			int least = goals.OpenPlay ? 0 : goal ?? 0;
			Fill(path, GameText.Get(RatingNames, line, fallback).Trim(), $"{value}", least > 0 && value >= least ? Good : Usual, least, least > 0 ? "\n" + GameText.Own("Needed: {0}", least) : string.Empty);
		}

		void Fill(string path, string name, string value, Color color, int goal, string more = "")
		{
			var item = GetNode<Control>(path);
			if (side != null && !side.IsAncestorOf(item)) return;
			item.TooltipText = $"{name}: {value}{more}";
			(item.GetNode<Label>("Name").Text, item.GetNode<Label>("Name").Visible) = (name, hasNames);
			var number = item.GetNode<Label>("Value");
			(number.Text, number.SelfModulate) = (value, color);
			if (item.GetNodeOrNull<Label>("Goal") is not { } needed) return;
			(needed.Text, needed.Visible) = ($"({goal})", goal > 0);
		}
	}
}
