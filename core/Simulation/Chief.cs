using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How soon the player should do something about it.</summary>
    public enum Urgency { None, Serious, Urgent }

    /// <summary>The overseer that knows more about a matter.</summary>
    public enum Expert { None, Workers, Military, Political, Granaries, Health, Temples, Treasury }

    /// <summary>What the chief overseer says about one matter, the line of his texts with the advice, if he has any, and who knows more.</summary>
    public sealed record Matter(ReportLine Text, Urgency Urgency, int? Advice, Expert Expert);

    /// <summary>The chief overseer goes through all that matters in the city, always in the same order.</summary>
    internal static class Chief
    {
        private const int Texts = 61, Units = 8, Money = 6;
        private const int PerLine = 10;

        public static IReadOnlyList<Matter> Review(SavedCity city, PopulationStanding people, Threat threat, IReadOnlyCollection<ScenarioEvent> events, Flood flood) =>
        [
            Sentiment(city), Migration(city, people), Employment(city), Stocks(city, people), Production(city, people), Health(city),
            Religion(city), Finances(city), Crime(city), Military(events, threat), Kingdom(events), Nilometer(flood),
        ];

        private static Matter Say(int line, Urgency urgency, int? advice, Expert expert, params object[] more) => new(new ReportLine([new GameTextLine(Texts, line), .. more]), urgency, advice, expert);

        private static Matter Sentiment(SavedCity city)
        {
            const int loathed = 20, idolized = 31, because = 31, adviceOnComplaint = 37, content = 42, bad = 30, fair = 50, most = 100;
            var complaint = (Complaint)city.People[PeopleFact.Complaint];
            int mood      = city.People.Mood;
            if (mood >= most) return Say(idolized, Urgency.None, null, Expert.None);
            if (mood >= fair) return Say(loathed + 1 + mood / PerLine, Urgency.None, content, Expert.None);
            var expert = complaint switch
            {
                Complaint.Food or Complaint.Slums => Expert.Granaries, Complaint.Jobs or Complaint.Wages => Expert.Workers, Complaint.Taxes => Expert.Treasury, _ => Expert.None,
            };
            // The original gives the wrong reason when people loathe the player: that of the next complaint.
            object[] reason = complaint == Complaint.None ? [] : [new GameTextLine(Texts, because + (int)complaint)];
            return Say(mood <= 0 ? loathed : loathed + 1 + mood / PerLine, mood < bad ? Urgency.Urgent : Urgency.Serious,
                complaint == Complaint.None ? content : adviceOnComplaint - 1 + (int)complaint, expert, reason);
        }

        private static Matter Migration(SavedCity city, PopulationStanding people)
        {
            const int war = 43, coming = 44, noRoom = 45, whyNot = 46, adviceComing = 66, adviceNoRoom = 69, adviceWhyNot = 70;
            if (people.IsAtWar) return Say(war, Urgency.Urgent, null, Expert.None);
            if (people.Reason == null) return Say(coming, Urgency.None, adviceComing, Expert.None);
            if (people.Reason == Population.NoRoom) return Say(noRoom, Urgency.Urgent, adviceNoRoom, Expert.Granaries);
            var (reason, expert) = (Complaint)city.People[PeopleFact.Complaint] switch
            {
                Complaint.Wages => (0, Expert.Workers), Complaint.Jobs => (1, Expert.Workers), Complaint.Food => (2, Expert.Granaries),
                Complaint.Taxes => (3, Expert.Treasury), Complaint.Slums => (4, Expert.None), _ => (5, Expert.None),
            };
            return Say(whyNot + reason, Urgency.Urgent, adviceWhyNot + reason, expert);
        }

        private static Matter Employment(SavedCity city)
        {
            const int idle = 76, missing = 80, fine = 84, adviceOnIdle = 85, adviceOnMissing = 89, adviceWhenFine = 93, few = 5, employees = 13;
            int unemployment = city.Workforce.Unemployment, needed = city.Workforce.Missing;
            if (unemployment <= few && needed <= few) return Say(fine, Urgency.None, adviceWhenFine, Expert.Workers);
            if (unemployment > 0)
            {
                int step = unemployment switch { > 17 => 0, > 10 => 1, > few => 2, _ => 3 };
                return Say(idle + step, UrgencyOf(step), adviceOnIdle + step, Expert.Workers, $"{unemployment}%");
            }
            int shortage = needed switch { > 20 => 0, > 10 => 1, _ => 2 };
            return Say(missing + shortage, UrgencyOf(shortage), adviceOnMissing + shortage, Expert.Workers, needed, new GameTextLine(Units, employees));
        }

        private static Urgency UrgencyOf(int step) => step switch { 0 => Urgency.Urgent, 1 => Urgency.Serious, _ => Urgency.None };

        private static Matter Stocks(SavedCity city, PopulationStanding people)
        {
            const int fromCapital = 94, low = 95, supplies = 98, months = 5, adviceWhenLow = 99, adviceWhenFine = 102;
            int advice = people.MonthsOfFood > 0 ? adviceWhenFine : adviceWhenLow;
            if (city.Scenario.IsFedByCapital) return Say(fromCapital, Urgency.None, advice, Expert.Granaries);
            return people.MonthsOfFood > 0 ? Say(supplies, Urgency.None, advice, Expert.Granaries, people.MonthsOfFood, new GameTextLine(Units, months))
                : Say(low, Urgency.Urgent, advice, Expert.Granaries);
        }

        private static Matter Production(SavedCity city, PopulationStanding people)
        {
            const int worst = 18, adviceOnWorst = 212;
            int step = city.Population > 0 ? Population.StepOf(people.Fed * 100 / city.Population) : 0;
            return Say(worst - step, UrgencyOf(step), adviceOnWorst + step, Expert.Granaries);
        }

        private static Matter Health(SavedCity city)
        {
            const int worst = 103, adviceOnWorst = 114;
            int step = city.Ratings.Health / PerLine;
            return Say(worst + step, step switch { < 2 => Urgency.Urgent, 2 => Urgency.Serious, _ => Urgency.None }, adviceOnWorst + step, Expert.Health);
        }

        private static Matter Religion(SavedCity city)
        {
            const int severalAngry = 125, content = 133, adviceOnAngry = 138, adviceWhenContent = 146, terrible = 20, most = 4;
            const int angry = 30, happy = 70, nearlyAngry = 40, nearlyHappy = 60; // the advice comes sooner than the news
            var moods = Enumerable.Range(0, BuildingCatalog.Gods).Select(god => city.Gods.DivineOf(Divine.Mood, god)).ToArray();
            int isTerrible = moods.Min() < terrible ? 1 : 0;
            int toCalm = Math.Min(most, moods.Count(mood => mood < nearlyAngry));
            int advice = toCalm > 0 ? adviceOnAngry + (most - toCalm) * 2 + isTerrible : adviceWhenContent + Math.Min(most, moods.Count(mood => mood > nearlyHappy));
            int hostile = Math.Min(most, moods.Count(mood => mood < angry));
            return hostile > 0 ? Say(severalAngry + (most - hostile) * 2 + isTerrible, isTerrible > 0 ? Urgency.Serious : Urgency.None, advice, Expert.Temples)
                : Say(content + Math.Min(most, moods.Count(mood => mood > happy)), Urgency.None, advice, Expert.Temples);
        }

        private static Matter Finances(SavedCity city)
        {
            const int untaxed = 151, risen = 152, same = 153, fallen = 154, adviceOnTaxes = 155, adviceOnRise = 156;
            if (city.Accounts.IsMostlyUntaxed) return Say(untaxed, Urgency.Serious, adviceOnTaxes, Expert.Treasury);
            int change = city.Funds - city.Accounts.BalanceLastYear;
            if (change == 0) return Say(same, Urgency.None, adviceOnRise + 1, Expert.Treasury);
            object[] amount = [Math.Abs(change), new GameTextLine(Money, 0)];
            return change > 0 ? Say(risen, Urgency.None, adviceOnRise, Expert.Treasury, amount) : Say(fallen, Urgency.Serious, adviceOnRise + 2, Expert.Treasury, amount);
        }

        private static Matter Crime(SavedCity city)
        {
            const int many = 159, none = 163, stolen = 164, adviceOnMany = 165;
            int step = city.Robberies switch { >= 10 => 0, >= 5 => 1, >= 2 => 2, 1 => 3, _ => none - many };
            return Say(many + step, UrgencyOf(step), adviceOnMany + step, Expert.Treasury, step == none - many ? [] : [city.Stolen, new GameTextLine(Texts, stolen)]);
        }

        private static Matter Military(IReadOnlyCollection<ScenarioEvent> events, Threat threat)
        {
            const int calm = 171, closing = 172, attacking = 173, atTheGates = 174, needed = 175, elsewhere = 176;
            const int adviceWhenCalm = 178;
            var battles = events.Where(each => each is { Kind: EventKind.Request, IsForTroops: true }).ToArray();
            int line = threat switch
            {
                Threat.Pharaoh => atTheGates, Threat.Here => attacking, Threat.Coming => closing,
                _ => battles.Any(each => each.Troops is TroopState.Away or TroopState.Winners or TroopState.Latecomers) ? elsewhere
                    : battles.Any(each => each.IsActive && each.State <= EventState.Overdue) ? needed : calm,
            };
            return Say(line, threat == Threat.None ? Urgency.None : Urgency.Urgent, adviceWhenCalm + line - calm, Expert.Military);
        }

        private static Matter Kingdom(IReadOnlyCollection<ScenarioEvent> events)
        {
            const int none = 187, adviceWhenNone = 191;
            int asked = events.Count(each => each is { Kind: EventKind.Request, IsActive: true, State: <= EventState.Overdue } && each.Item != 0);
            int step  = asked switch { 0 => 0, <= 2 => 1, <= 4 => 2, _ => 3 };
            return Say(none - step, Urgency.None, adviceWhenNone - step, Expert.Political);
        }

        private static Matter Nilometer(Flood flood)
        {
            const int worst = 192, adviceOnWorst = 198;
            return Say(worst + flood.Quality, UrgencyOf(flood.Quality), adviceOnWorst + flood.Quality, Expert.Granaries);
        }

        /// <summary>The line that says when the water should come: there are two for each month, from June to September. None for a flood that fails.</summary>
        public static GameTextLine? DateOf(Flood flood)
        {
            const int earlyJanuary = 194, earlyJune = 204, lateSeptember = 211;
            int line = earlyJanuary + flood.HalfMonth;
            return flood.Quality > 0 && line is >= earlyJune and <= lateSeptember ? new GameTextLine(Texts, line) : null;
        }
    }
}
