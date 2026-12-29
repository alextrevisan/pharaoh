using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A line about each thing that matters in the city. A click on it brings the advice, and a way to the overseer who knows more.</summary>
public partial class ChiefReport : OverseerReport
{
	private const int Texts = 61, FirstName = 1, ClickLine = 218, GrayHeight = 272, NoteHeight = 176;

	/// <summary>The player wants to see another overseer.</summary>
	public event Action<int> OverseerAsked;
	public event Action HelpAsked;

	public override void Show(SavedCity city, CityLife life)
	{
		var (matters, flood) = life.Records.Review;
		var list = GetNode("%Matters");
		var row  = GetNode<Button>("%Matter");
		for (int i = 0; i < matters.Count; i++)
		{
			var matter = matters[i];
			var each   = i == 0 ? row : (Button)row.Duplicate();
			if (i > 0) list.AddChild(each);
			each.GetNode<Label>("Name").Text = Text(new GameTextLine(Texts, FirstName + i));
			var words = each.GetNode<Label>("Words");
			words.Text = string.Join(" ", matter.Text.Parts.Select(part => part is GameTextLine line ? Text(line) : part.ToString()));
			words.ThemeTypeVariation = matter.Urgency switch { Urgency.Urgent => "YellowLabel", Urgency.Serious => "WhiteLabel", _ => "DarkLabel" };
			if (matter.Advice is { } advice) each.Pressed += () => Advise(advice, matter.Expert);
		}
		GetNode<Label>("%Flood").Text = flood is { } date ? Text(date) : string.Empty;
		GetNode<Label>("%Click").Text = Text(new GameTextLine(Texts, ClickLine));
	}

	private void Advise(int advice, Expert expert)
	{
		var note = OverseerNote.Open(this, Text(new GameTextLine(Texts, advice)), GrayHeight, NoteHeight);
		int? overseer = expert switch
		{
			Expert.Workers => Overseers.Workers, Expert.Military => Overseers.Military, Expert.Political => Overseers.Political, Expert.Granaries => Overseers.Population,
			Expert.Health => Overseers.Health, Expert.Temples => Overseers.Temples, Expert.Treasury => Overseers.Treasury, _ => null,
		};
		note.OfferMore(overseer);
		note.MoreAsked += () =>
		{
			if (overseer is { } who) OverseerAsked?.Invoke(who);
			else HelpAsked?.Invoke();
		};
	}

	private static string Text(GameTextLine line) => GameText.Get(line.Section, line.Line, string.Empty).Trim();
}
