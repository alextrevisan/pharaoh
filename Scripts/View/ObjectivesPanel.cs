using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Description of a map or mission: date, terrain and winning conditions.</summary>
public partial class ObjectivesPanel : Control
{
	private const int Terms         = 44;
	private const int MonumentLines = 3;

	/// <summary>Without a scenario (missing or unreadable file), shows only the name and subtitle.</summary>
	public void ShowScenario(string name, string subtitle, Scenario scenario)
	{
		SetText("%Title", name);
		SetText("%Subtitle", subtitle);
		SetText("%Year", scenario == null ? string.Empty : ScenarioText.Year(scenario.StartYear));
		ShowDetails(scenario != null);
		if (scenario == null) return;

		SetText("%Climate", ScenarioText.Climate(scenario));
		SetText("%Land", ScenarioText.Land(scenario));
		SetText("%Military", ScenarioText.Military(scenario));
		SetText("%MissionDifficulty", ScenarioText.Difficulty(scenario));

		GetNode<Control>("%WinConditions").Visible = !scenario.OpenPlay;
		SetText("%OpenPlay", !scenario.OpenPlay ? string.Empty : GameText.Get(145, 0,
			"This mission has no winning or losing conditions.  It is about city building, pure and simple."));

		// Each goal has its own line, which is empty when the goal does not apply.
		SetText("%WinTitle", GameText.Get(Terms, 127, "Win conditions"));
		SetText("%Culture", Goal(scenario.Culture, 129, "Culture"));
		SetText("%Prosperity", Goal(scenario.Prosperity, 130, "Prosperity"));
		SetText("%Kingdom", Goal(scenario.Kingdom, 132, "Kingdom"));
		SetText("%People", Goal(scenario.Population, 133, "People"));
		SetText("%Housing", ScenarioText.HousingGoal(scenario));
		SetText("%Years", scenario.SurvivalYears != null
			? Goal(scenario.SurvivalYears, 135, "Survival years")
			: Goal(scenario.TimeLimitYears, 134, "Years maximum"));
		for (int i = 0; i < MonumentLines; i++)
			SetText($"%Monument{i + 1}", ScenarioText.Monument(scenario.Monuments.ElementAtOrDefault(i)));
	}

	/// <summary>Hides or shows everything below the year.</summary>
	public void ShowDetails(bool visible) => GetNode<Control>("%Details").Visible = visible;

	private static string Goal(int? value, int text, string fallback) =>
		value == null ? string.Empty : $"{value}  {GameText.Get(Terms, text, fallback)}";

	private void SetText(string node, string text) => GetNode<Label>(node).Text = text;
}
