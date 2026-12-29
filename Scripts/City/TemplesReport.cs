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
	private static readonly TextSection Texts = new(59);
	private const int Names = 157, Titles = 158, Roles = 187;
	private const int FirstGod = 32, GrayHeight = 208, NoteHeight = 208;
	private const int FirstMood = 20, LastMood = 30, FeelingsPerIcon = 10, MoodsPerWord = 10;

	/// <summary>A festival was paid for.</summary>
	public event Action Paid;

	[Export] public Texture2D Kindness { get; set; }
	[Export] public Texture2D Anger { get; set; }

	public override void Show(SavedCity city, CityLife life)
	{
		this.Write("%ComplexesHeader", $"{Texts[5]}\n{Texts[2]}");
		this.Write("%TemplesHeader", Texts[1]);
		this.Write("%ShrinesHeader", GameText.Get(28, 150, "Shrines"));
		this.Write("%MonthsHeader", $"{Texts[6]}\n{Texts[8]}\n{Texts[7]}");
		this.Write("%MoodHeader", Texts[3]);
		var rows  = GetNode("%Gods");
		var scene = GD.Load<PackedScene>("res://Ui/god_row.tscn");
		foreach (var (god, standing) in life.Records.Worship.Select((standing, god) => (god, standing)))
		{
			var row = scene.Instantiate<Button>();
			Fill(row, god, standing);
			row.Pressed += () => OverseerNote.Open(this, Texts[FirstGod + god], GrayHeight, NoteHeight);
			rows.AddChild(row);
		}
		this.Write("%Advice", Texts[life.Records.WorshipAdvice]);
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
		Put("%Mood", isKnown ? $"{Texts[Math.Min(LastMood, FirstMood + standing.Mood / MoodsPerWord)]} " : "        -");
		if (!isKnown) return;
		AddIcons(Kindness, standing.Kindness);
		AddIcons(Anger, standing.Anger);

		void AddIcons(Texture2D icon, int feeling)
		{
			for (int i = 0; i < feeling / FeelingsPerIcon; i++)
				row.GetNode("%Feelings").AddChild(new TextureRect { Texture = icon, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
		}
	}
}
