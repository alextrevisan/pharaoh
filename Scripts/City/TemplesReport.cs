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
	private const int Texts = 59, FestivalTexts = 58, FestivalAdvice = 295, Names = 157, Titles = 158, Roles = 187, Problems = 5, MonthNames = 160;
	private const int FirstGod = 32, GrayHeight = 208, NoteHeight = 208;
	private const int FirstMood = 20, LastMood = 30, FeelingsPerIcon = 10, MoodsPerWord = 10;

	/// <summary>A festival was paid for.</summary>
	public event Action Paid;

	[Export] public Texture2D Kindness { get; set; }
	[Export] public Texture2D Anger { get; set; }

	private SavedCity _city;
	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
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
		GetNode<Button>("%Hold").Pressed += Hold;
		ShowFestival();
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

	private void ShowFestival()
	{
		var festivals = _life.Festivals;
		int since     = festivals.MonthsSinceLast, left = festivals.MonthsLeft;
		bool isPreparing = festivals.Preparing != FestivalSize.None;
		Write("%Since", $"{since} {GameText.Get(8, since == 1 ? 4 : 5, "Months")} {Festival(15)}");
		GetNode<CanvasItem>("%Hold").Visible      = !isPreparing;
		GetNode<CanvasItem>("%Preparing").Visible = isPreparing;
		GetNode<Label>("%Hold/Text").Text = Festival(festivals.IsTired ? 52 : 16);
		if (isPreparing)
			Write("%Preparing", $"{Festival(left > festivals.UsualMonths ? 53 : 34)}   {(left == 1 ? Festival(54) : GameText.Get(MonthNames, (_city.CurrentMonth + left) % 12, string.Empty))}");
		int advice = isPreparing ? festivals.Preparing switch { FestivalSize.Common => 10, FestivalSize.Lavish => 20, _ => 31 } + left - 1
			: festivals.IsTired ? since switch { <= 1 => 7, <= 6 => 8, _ => 9 }
			: since switch { <= 1 => 0, <= 6 => 1, <= 12 => 2, <= 18 => 3, <= 24 => 4, <= 30 => 5, _ => 6 };
		Write("%FestivalAdvice", GameText.Get(FestivalAdvice, advice, string.Empty));
	}

	private void Hold()
	{
		int? problem = _life.Festivals.Problem switch
		{
			FestivalProblem.NoSquare => 88,
			FestivalProblem.NoCredit => 96,
			_                        => null,
		};
		if (problem is { } line)
		{
			ConfirmDialog.ShowNotice(this, GameText.Get(Problems, line, "Festival"), GameText.Get(Problems, line + 1, string.Empty));
			return;
		}
		var dialog = GD.Load<PackedScene>("res://Ui/festival_dialog.tscn").Instantiate<FestivalDialog>();
		dialog.Ordered += () =>
		{
			ShowFestival();
			Paid?.Invoke();
		};
		AddChild(dialog);
		dialog.Open(_life);
	}

	private void Write(string path, string text) => GetNode<Label>(path).Text = text;
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
	private static string Festival(int line) => GameText.Get(FestivalTexts, line, string.Empty).Trim();
}
