using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The funds, the population and the date, which the bar at the top has in the original too.</summary>
/// <param name="screen">The interface, which has their labels.</param>
/// <param name="status">What else the bar tells, with the boxes that go under them.</param>
internal sealed class CityStatusLine(Control screen, CityStatus status)
{
	private const float WideScreen = 800;

	public void Show(int funds, int population, int month, int year)
	{
		ShowFunds(funds);
		screen.GetNode<Label>("%Population").Text = $"{GameText.Get(6, 1, "Pop")}{Gap}{Numbers.Of(population)}";
		screen.GetNode<Label>("%Date").Text       = GameText.Get(25, month, string.Empty);
		screen.GetNode<Label>("%Year").Text       = ScenarioText.Year(year).Replace(" ", IsNarrow ? "" : Language.Current == Language.English ? "  " : " ");
		status.Refresh();
	}

	private bool IsNarrow => screen.Size.X < WideScreen;
	/// <summary>Between a name and its number.</summary>
	private string Gap => IsNarrow ? " " : "   ";

	/// <summary>At the minimum width, everything sits closer together, so the date fits.</summary>
	public void Place()
	{
		Move("%Funds", IsNarrow ? -70 : -17);
		Move("%Population", IsNarrow ? 46 : 133);
		foreach (string box in new[] { "%FundsBox", "%PopulationBox" }) status.GetNode<Control>(box).Visible = !IsNarrow;
		var when = screen.GetNode<HBoxContainer>("When");
		when.GrowHorizontal = Control.GrowDirection.Begin; // dates are longer in some languages
		when.OffsetLeft = IsNarrow ? -144 : -140;
		when.AddThemeConstantOverride("separation", IsNarrow ? 0 : 11);

		void Move(string path, float left)
		{
			var label = screen.GetNode<Label>(path);
			float width = label.OffsetRight - label.OffsetLeft;
			(label.OffsetLeft, label.OffsetRight) = (left, left + width);
		}
	}

	/// <summary>A debt is in another color.</summary>
	public void ShowFunds(int funds)
	{
		var label = screen.GetNode<Label>("%Funds");
		label.Text               = $"{GameText.Get(6, 0, "Db")}{Gap}{Numbers.Of(funds)}";
		label.ThemeTypeVariation = funds < 0 ? "YellowLabel" : string.Empty;
		status.ShowDebt();
	}
}
