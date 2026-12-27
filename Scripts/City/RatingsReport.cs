using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A column for each rating of the city, as tall as it is good. Each one has an explanation.</summary>
public partial class RatingsReport : OverseerReport
{
	private const int Texts = 53, Tips = 68, FirstTip = 104;
	private const float HeightPerPoint = 1.5f;

	public override void Show(SavedCity city, CityLife life)
	{
		var goals = city.Scenario;
		string needed = Text(5);
		GetNode<Label>("%Population").Text = $"{Text(6)}  {city.Population}";
		GetNode<Label>("%Needed").Text     = goals.Population is { } people ? $"{people}  {needed}" : Text(7);
		GetNode<Label>("%Text").Text       = Text(8);
		GetNode<Label>("%Text").HorizontalAlignment = HorizontalAlignment.Center;

		(Rating Rating, int Value, int? Goal)[] ratings =
		[
			(Rating.Culture, city.Culture, goals.Culture), (Rating.Prosperity, city.Prosperity, goals.Prosperity),
			(Rating.Monument, city.Monument, goals.Monument), (Rating.Kingdom, city.Kingdom, goals.Kingdom),
		];
		foreach (var (rating, value, goal) in ratings)
		{
			var column = GetNode($"%{rating}Column");
			column.GetNode<Control>("Shaft").CustomMinimumSize = new Vector2(42, value * HeightPerPoint);
			column.GetNode<CanvasItem>("Capital").Visible = value > 0 && value >= (goal ?? 0);

			string name = Text((int)rating + 1);
			var button  = GetNode<Button>($"%{rating}");
			button.GetNode<Label>("Name").Text  = name;
			button.GetNode<Label>("Value").Text = value.ToString();
			button.GetNode<Label>("Goal").Text  = goal is { } least ? $"{least} {needed}" : string.Empty;
			button.TooltipText = GameText.Get(Tips, FirstTip + (int)rating, string.Empty);
			button.Pressed    += () => Explain(name, AdviceOn(rating, life), rating == Rating.Prosperity);
		}
	}

	public override void MakeRoomFor(float titleEnd)
	{
		float needs = titleEnd + 12 - GetNode<Label>("%Population").Position.X;
		foreach (string path in new[] { "%Population", "%Needed" }) GetNode<Label>(path).Position += new Vector2(Mathf.Max(0, needs), 0);
	}

	/// <summary>The original does not tell how far prosperity can go.</summary>
	private static string[] AdviceOn(Rating rating, CityLife life)
	{
		var advice = life.AdviceOn(rating).Select(Text).ToArray();
		if (rating == Rating.Prosperity && SettingsManager.Instance.ShowsMoreReports && advice.Length > 0) advice[0] += " " + GameText.Own("Today's houses allow {0}.", life.HighestProsperity);
		return advice;
	}

	/// <summary>The advice about prosperity starts with where it is going, in the same line as its name.</summary>
	private void Explain(string name, string[] advice, bool isOneLine)
	{
		var label = GetNode<Label>("%Text");
		(label.HorizontalAlignment, label.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
		label.Text = isOneLine ? $"{name} {string.Join("\n", advice)}" : $"{name}\n{string.Join("\n", advice)}";
	}

	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
