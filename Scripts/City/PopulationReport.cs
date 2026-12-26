using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>Three graphs about the people, one of them large, and what there is for them to eat and to live in.</summary>
public partial class PopulationReport : OverseerReport
{
	private enum Graph { History, Census, Society }

	private const int Texts = 55, Units = 8, Months = 25, Messages = 61; // text sections
	private const int FirstName = 3, FirstCaption = 6, Huts = 9, Estates = 10, FedByCapital = 11, ForMonths = 12, Housing = 16, Newcomers = 18, Newcomer = 19, Produced = 34;
	private const int GranaryHolds = 6, Month = 4, War = 43, GraphTip = 113, Tips = 68;
	private const int YearsPerLabel = 10, WidthPerYear = 4, SmallestHistory = 20, LargestSmallHistory = 100;

	// How many months the graph of the history may show.
	private static readonly int[] Spans = [20, 40, 100, 200, 400];

	// Stays from one visit to the next.
	private static Graph _chosen = Graph.History;

	/// <summary>Another graph was chosen, with its own title.</summary>
	public event Action<string> Titled;

	private SavedCity _city;
	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		foreach (var button in new[] { "%First", "%Second" }.Select(name => GetNode<Button>(name))) button.TooltipText = GameText.Get(Tips, GraphTip, string.Empty);
		GetNode<Button>("%First").Pressed  += () => Choose(Others()[0]);
		GetNode<Button>("%Second").Pressed += () => Choose(Others()[1]);
		if (SettingsManager.Instance.ShowsMoreReports) OfferHouses();
		Describe(life.Population);
		Choose(_chosen);
	}

	/// <summary>A button that shows the houses of each level instead of the large graph.</summary>
	private void OfferHouses()
	{
		var houses = GD.Load<PackedScene>("res://Ui/housing_report.tscn").Instantiate<HousingReport>();
		houses.Hide();
		AddChild(houses);
		houses.Show(_life.Houses);
		var button = GetNode<Button>("%Houses");
		button.Show();
		button.Pressed += () => houses.Visible = !houses.Visible;
		foreach (string graph in new[] { "%First", "%Second" }) GetNode<Button>(graph).Pressed += houses.Hide;
	}

	private static Graph[] Others() => Enum.GetValues<Graph>().Where(graph => graph != _chosen).ToArray();

	private void Choose(Graph chosen)
	{
		_chosen = chosen;
		Titled?.Invoke(Text((int)chosen));
		var large = GetNode<PopulationGraph>("%Large");
		large.Show(ValuesOf(chosen, isLarge: true));
		Write("%Top", Numbers.Of(large.Top));
		Write("%Half", Numbers.Of(large.Top / 2));
		Write("%Caption", Text(FirstCaption + (int)chosen));

		GetNode<CanvasItem>("%Ages").Visible = chosen == Graph.Census;
		GetNode<CanvasItem>("%Ends").Visible = chosen == Graph.History;
		GetNode<CanvasItem>("%Classes").Visible = chosen == Graph.Society;
		if (chosen == Graph.History) WriteDates();
		else if (chosen == Graph.Census) WriteAges();
		else (GetNode<Label>("%Huts").Text, GetNode<Label>("%Estates").Text) = (Text(Huts), Text(Estates));

		var others = Others();
		foreach (var (button, graph) in new[] { "%First", "%Second" }.Zip(others))
		{
			GetNode(button).GetNode<PopulationGraph>("Graph").Show(ValuesOf(graph, isLarge: false));
			GetNode(button).GetNode<Label>("Name").Text = Text(FirstName + (int)graph);
		}
	}

	private IReadOnlyList<int> ValuesOf(Graph graph, bool isLarge) => graph switch
	{
		Graph.History => _city.PopulationOf(isLarge ? Span : Span > Spans[1] ? LargestSmallHistory : SmallestHistory),
		Graph.Census  => Enumerable.Range(0, SavedCity.Ages).Select(_city.PeopleAged).ToArray(),
		_             => _life.PeopleByLevel,
	};

	private int Span => Spans.FirstOrDefault(span => _city.MonthsRecorded <= span, Spans[^1]);

	/// <summary>The first and the last months of the history: the graph starts with the mission until there are more months than it shows.</summary>
	private void WriteDates()
	{
		int first = _city.Scenario.StartYear * SavedCity.MonthsPerYear, last = first + Span;
		if (_city.MonthsRecorded > Span)
		{
			last  = _city.CurrentYear * SavedCity.MonthsPerYear + _city.CurrentMonth - 1;
			first = last - Span;
		}
		Write("%Start", DateOf(first));
		Write("%End", DateOf(last));
	}

	private static string DateOf(int month) =>
		$"{GameText.Get(Months, Mathf.PosMod(month, SavedCity.MonthsPerYear), string.Empty)} {ScenarioText.Year(Mathf.FloorToInt(month / (float)SavedCity.MonthsPerYear))}";

	private void WriteAges()
	{
		var ages = GetNode("%Ages");
		if (ages.GetChildCount() > 1) return;
		var sample = ages.GetChild<Label>(0);
		sample.Text = "0";
		for (int age = YearsPerLabel; age <= SavedCity.Ages; age += YearsPerLabel)
		{
			var label = (Label)sample.Duplicate();
			label.Text      = age.ToString();
			label.Position += new Vector2(age * WidthPerYear, 0);
			ages.AddChild(label);
		}
	}

	private void Describe(PopulationStanding standing)
	{
		Write("%Fed", $"{Text(Produced)}  {Numbers.Of(standing.Fed)}  {Text(Produced + 1)}");
		Write("%Balance", Text(standing.Balance));
		string holds  = $"{standing.Granaries} {Unit(GranaryHolds, standing.Granaries)}  {Text(standing.Stock)}";
		Write("%Stock", _city.Scenario.IsFedByCapital ? Text(FedByCapital)
			: standing.Stock == ForMonths ? $"{holds}  {standing.MonthsOfFood} {Unit(Month, standing.MonthsOfFood)}" : holds);
		Write("%Housing", $"{Text(Housing)}  {Numbers.Of(standing.Room)}  {Text(Housing + 1)}");
		Write("%Migration", Text(standing.Migration));
		Write("%Reason", standing.IsAtWar ? GameText.Get(Messages, War, string.Empty).Trim()
			: standing.Reason is { } reason ? Text(reason) : $"{Numbers.Of(standing.Arrivals)} {Text(standing.Arrivals == 1 ? Newcomer : Newcomers)}");
	}

	/// <summary>The word for one of them is just before the one for many.</summary>
	private static string Unit(int one, int count) => GameText.Get(Units, count == 1 ? one : one + 1, string.Empty).Trim();

	private void Write(string path, string text) => GetNode<Label>(path).Text = text;
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
