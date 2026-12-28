using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>How many houses of each level the city has, who lives in them and who still may. The original does not have it.</summary>
public partial class HousingReport : Control
{
	private const int LevelNames = 29; // text section

	/// <summary>One line: a name and three numbers.</summary>
	[Export] public PackedScene Row { get; set; }

	public void Show(IReadOnlyList<HousesOfLevel> levels)
	{
		var columns = new[] { "%Humble", "%Wealthy" }.Select(path => GetNode(path)).ToArray();
		int half    = (levels.Count + 1) / columns.Length;
		foreach (var column in columns) Add(column, "", GameText.Own("Houses"), GameText.Own("People"), GameText.Own("Room"), false);
		foreach (var level in levels)
			Add(columns[level.Level / half], GameText.Get(LevelNames, level.Level, $"Level {level.Level + 1}").Trim(), $"{level.Houses}", $"{level.People}", $"{level.Room}", level.Houses == 0);
	}

	private void Add(Node column, string name, string houses, string people, string room, bool isFaint)
	{
		var row = Row.Instantiate<Control>();
		foreach (var (path, text) in new[] { ("Name", name), ("Houses", houses), ("People", people), ("Room", room) }) row.GetNode<Label>(path).Text = text;
		if (isFaint) row.Modulate = new Color(1, 1, 1, 0.45f);
		column.AddChild(row);
	}
}
