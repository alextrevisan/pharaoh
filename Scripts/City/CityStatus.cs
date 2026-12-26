using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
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
	private const float Margin = 12;

	[Export] public Color Good { get; set; }
	[Export] public Color Usual { get; set; }
	[Export] public Color Low { get; set; }
	[Export] public Color Bad { get; set; }

	/// <summary>By its place in the menu.</summary>
	public event Action<int> OverseerAsked;

	/// <summary>The space at each side, between what the original has in the bar.</summary>
	public Func<(float Left, float Right)[]> Room { private get; set; }

	private SavedCity _city;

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
		if (!Visible) return;
		Write(hasNames: true);
		foreach (var (side, room) in new[] { "%Ratings", "%Others" }.Select(path => GetNode<Control>(path)).Zip(Room()))
		{
			float space = room.Right - room.Left - Margin * 2;
			if (side.GetCombinedMinimumSize().X > space) Write(hasNames: false, side);
			var size = side.GetCombinedMinimumSize();
			side.Visible  = size.X <= space;
			side.Size     = new Vector2(size.X, Size.Y);
			side.Position = new Vector2(room.Left + (room.Right - room.Left - size.X) / 2, 0);
		}
	}

	/// <summary>All of them, or those of one side.</summary>
	private void Write(bool hasNames, Control side = null)
	{
		var goals = _city.Scenario;
		Rate("%Culture", 1, "Culture", _city.Culture, goals.Culture);
		Rate("%Prosperity", 2, "Prosperity", _city.Prosperity, goals.Prosperity);
		Rate("%Monument", 3, "Monument", _city.Monument, goals.Monument);
		Rate("%Kingdom", 4, "Kingdom", _city.Kingdom, goals.Kingdom);
		Fill("%Health", "Health", $"{_city.Health}", _city.Health > Healthy ? Good : _city.Health < Sick ? Bad : Usual, string.Empty);
		var family = _city.Family;
		var (color, gift) = family.CanSend(GiftSize.Lavish) ? (Good, "Enough for a lavish gift") : family.CanSend(GiftSize.Generous) ? (Usual, "Enough for a generous gift")
			: family.CanSend(GiftSize.Modest) ? (Low, "Enough for a modest gift") : (Bad, "Not enough for a gift");
		Fill("%Savings", "Savings", $"{family.Savings}", color, $"\n{gift}");

		void Rate(string path, int line, string fallback, int value, int? goal)
		{
			int least = goals.OpenPlay ? 0 : goal ?? 0;
			Fill(path, GameText.Get(RatingNames, line, fallback).Trim(), least > 0 ? $"{value} ({least})" : $"{value}", least > 0 && value >= least ? Good : Usual, least > 0 ? $"\nNeeded: {least}" : string.Empty);
		}

		void Fill(string path, string name, string value, Color color, string more)
		{
			var label = GetNode<Label>(path);
			if (side != null && label.GetParent() != side) return;
			label.Text        = hasNames ? $"{name} {value}" : value;
			label.TooltipText = $"{name}: {value}{more}";
			label.AddThemeColorOverride("font_color", color);
		}
	}
}
