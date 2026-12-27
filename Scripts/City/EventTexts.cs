using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>Writes the news of the events with the phrases of the original.</summary>
public static class EventTexts
{
	private const int Nations = 37, FirstArmyName = 28, Ranks = 32, FirstGreeting = 11;
	// These are counted one by one, and the others in loads of a hundred.
	private static readonly int[] Whole = [EventItems.Deben, EventItems.Troops, 10, 24, 25, 26, 28, 30];

	private static EventPhrases _phrases; // in the current language

	static EventTexts() => Language.Changed += () => _phrases = null;

	public static EventPhrases Phrases => _phrases ??=
		EventPhrases.Parse(GameFolder.ReadText(PharaohFiles.EventPhrases)).In(name => OriginalTexts.Of(Edition.EventPlace(name)));

	/// <summary>Reads all that the news need, on any thread. The first ones would stop the city for that, and for longer if the disk is asleep.</summary>
	public static void Prepare()
	{
		GameText.Prepare();
		MessageWindow.Prepare();
		_ = Phrases;
	}

	/// <summary>The nation of the foreign armies of the scenario.</summary>
	public static int Enemy { get; set; }

	public static EventNews NewsOf(StoredMessage message, SavedCity city) => city.Messages.NewsOf(message, Phrases);

	public static string TitleOf(EventNews news) => EventPhrases.Fill(Phrases[news.Title], ValuesOf(news.Facts));

	public static string TextOf(EventNews news)
	{
		var values = ValuesOf(news.Facts);
		values["reason_phrase"] = EventPhrases.Fill(Phrases[news.Reason], ValuesOf(news.ReasonFacts));
		return EventPhrases.Fill(Phrases[news.Text], values);
	}

	public static int AmountOf(int item, int amount) => Whole.Contains(item) ? amount : amount * Commerce.Load;

	private static Dictionary<string, string> ValuesOf(EventFacts facts) => new()
	{
		["greeting"]       = GameText.Get(Ranks, FirstGreeting, string.Empty),
		["player_name"]    = FamilyHome.FamilyName ?? string.Empty,
		["item"]           = CommerceReport.NameOf(Math.Max(0, facts.Item)),
		["amount"]         = AmountOf(facts.Item, facts.Amount).ToString(),
		["amount_granted"] = AmountOf(facts.Item, facts.Amount).ToString(),
		["time_allotted"]  = facts.Months.ToString(),
		["time_until_attack"] = facts.Months.ToString(),
		["travel_time"]    = facts.Months.ToString(),
		["a_foreign_army"] = GameText.Get(Nations, FirstArmyName + Enemy, string.Empty),
		["city_name"]      = facts.City < 0 ? string.Empty : CityNames.Of(facts.City),
	};
}
