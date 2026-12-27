using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>What the gods feel about the city, and the next festival.</summary>
public partial class TemplesReport : OverseerReport
{
	private const int Texts = 59, Names = 157, Titles = 158, Roles = 187;
	private const int FirstGod = 32, GrayHeight = 208, NoteHeight = 208;
	private const int FirstMood = 20, LastMood = 30, FeelingsPerIcon = 10, MoodsPerWord = 10;

	/// <summary>A festival was paid for.</summary>
	public event Action Paid;

	[Export] public Texture2D Kindness { get; set; }
	[Export] public Texture2D Anger { get; set; }

	public override void Show(SavedCity city, CityLife life)
	{
		Write("%ComplexesHeader", $"{Text(5)}\n{Text(2)}");
		Write("%TemplesHeader", Text(1));
		Write("%ShrinesHeader", GameText.Get(28, 150, "Shrines"));
		Write("%MonthsHeader", $"{Text(6)}\n{Text(8)}\n{Text(7)}");
		Write("%MoodHeader", Text(3));
		var rows  = GetNode("%Gods");
		var scene = GD.Load<PackedScene>("res://Ui/god_row.tscn");
		foreach (var (god, standing) in life.Worship.Select((standing, god) => (god, standing)))
		{
			var row = scene.Instantiate<Button>();
			Fill(row, god, standing);
			row.Pressed += () => OverseerNote.Open(this, Text(FirstGod + god), GrayHeight, NoteHeight);
			rows.AddChild(row);
		}
		Write("%Advice", Text(life.WorshipAdvice));
		var festival = GetNode<FestivalBox>("Festival");
		festival.Paid += () => Paid?.Invoke();
		festival.Open(city, life, this);
	}

	private void Fill(Node row, int god, GodStanding standing)
	{
		bool isKnown = standing.Role != 0;
		string Count(int count) => isKnown ? count.ToString() : "-";
		void Put(string path, string text) => row.GetNode<Label>(path).Text = text;
		Put("%Name", GameText.Get(Names, god, string.Empty));
		Put("%Title", GameText.Get(Titles, god, string.Empty));
		Put("%Role", GameText.Get(Roles, standing.Role, string.Empty));
		Put("%Complexes", Count(standing.Complexes));
		Put("%Temples", Count(standing.Temples));
		Put("%Shrines", Count(standing.Shrines));
		Put("%Months", Count(standing.MonthsSinceFestival));
		Put("%Mood", isKnown ? $"{Text(Math.Min(LastMood, FirstMood + standing.Mood / MoodsPerWord))} " : "        -");
		if (!isKnown) return;
		AddIcons(Kindness, standing.Kindness);
		AddIcons(Anger, standing.Anger);

		void AddIcons(Texture2D icon, int feeling)
		{
			for (int i = 0; i < feeling / FeelingsPerIcon; i++)
				row.GetNode("%Feelings").AddChild(new TextureRect { Texture = icon, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
		}
	}

	private void Write(string path, string text) => GetNode<Label>(path).Text = text;
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
