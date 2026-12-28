using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the player may answer to a gift.</summary>
    [Flags]
    public enum GiftAnswer { None = 0, Refuse = 1, Postpone = 2, Accept = 4 }

    /// <summary>What the military overseer knows about armies, from the least to the worst.</summary>
    public enum Threat { None, Coming, Here, Pharaoh }

    /// <summary>
    /// News of an event: the names of its title, text and reason in the file of phrases, with what each one mentions. The
    /// gifts also have what may be answered.
    /// </summary>
    public sealed record EventNews(string Title, string Text, string Reason, EventFacts Facts, EventFacts ReasonFacts, int Event, GiftAnswer Answers,
        int Invasion = 0, (int X, int Y)? Place = null)
    {
        /// <summary>An army is here, and not only on its way.</summary>
        public bool TellsAttack => Title.Contains("_attacks_you", StringComparison.Ordinal) && Text.EndsWith("_alert", StringComparison.Ordinal);
    }

    /// <summary>
    /// What the scenario has happen to the city: requests, gifts, routes that open and close, and changes of prices, of
    /// what the others trade and of the standing in the kingdom. Once a month.
    /// </summary>
    internal class Events(CityScene scene, Storage storage, Ratings ratings, Fires fires, Flood flood, Crime crime, Invasions invasions, Fleets fleets, Army army, Navy navy, EventReasons? reasons)
    {
        private const int ReminderMonths = 6, OverdueMonths = 24, OverduePenalty = 3;
        private const int LongestTravel = 4; // in months, of what is sent
        private const int CheapestBuyer = 2;
        private const int LongestChain = 8;
        private const int Completed = 0, Refused = 1, TooLate = 2, Defeated = 3;
        private const int GiftCause = 51, GiftEffect = 35, FirstRequestCause = 8, FirstRequestEffect = 2;
        private const int LowestWages = 5, HighestWages = 45;
        private const int DaysOfStorm = 48;
        private const int LeastFloodChange = 3, MostFloodChange = 10, FloodChange = 10;
        private const int Desert = 2;
        private const int FloodedPit = 271, WaveOfCrime = 491; // messages
        private const int WinnersAreBack = 287, LatecomersAreBack = 288; // messages
        private const int UsualReminder = 6, MonthsTooFar = 2, AllDie = 100;
        private const int ArmyRecalled = 120, Forgiven = 15, FirstNotice = 1;
        // Months before an army arrives, with the bit that remembers it was told.
        private static readonly (int Months, int Bit, string? Text)[] Reminders =
            [(24, 2, "2year_reminder"), (12, 4, "1year_reminder"), (6, 8, "6month_warning"), (1, 16, "1month_warning")];
        private const string Because = "A", ByTheWay = "B", Although = "C";

        // How much health bad water takes from a city that has more than so much of it.
        private static readonly (int Health, int Loss)[] BadWaterHarm = [(80, 50), (60, 40), (-1, 25)];

        private static readonly string[] RequestNames = ["general_request", "", "", "great_festival", "project", "famine", "threat"];
        // As in the table of reasons, which has the requests that may be answered with goods one after the other.
        private static readonly RequestKind[] RequestOrder = [RequestKind.General, RequestKind.Festival, RequestKind.Project, RequestKind.Famine, RequestKind.Threat];

        /// <summary>The name of the news of an event, what comes after "title" in it, and its places in the table of reasons.</summary>
        private readonly record struct Phrase(string Name, string Side, int Cause, int Effect);

        private readonly SavedCity _city = scene.City;
        private int _chained;
        private EventList List => _city.Events;

        public event Action<EventNews>? Told;
        /// <summary>The number of a message of the game that tells what happened, instead of the phrases about events.</summary>
        public event Action<int>? Announced;
        /// <summary>The same, about something in a place of the city.</summary>
        public event Action<int, (int X, int Y)>? AnnouncedAt;
        /// <summary>There is enough to answer a request that could not be answered before.</summary>
        public event Action<ScenarioEvent>? Ready;

        /// <summary>The requests that wait for an answer.</summary>
        public IEnumerable<ScenarioEvent> Requests =>
            List.All.Where(each => each.IsWaiting);

        public void TurnMonth()
        {
            // What began before goes first, so what begins now has all its months.
            int running = List.Count;
            for (int i = 0; i < running; i++)
            {
                var each = List[i];
                if (!each.IsActive) continue;
                if (each.IsForTroops) ContinueBattle(each);
                else if (each.Kind == EventKind.Request) Continue(each);
                else if (each.Kind == EventKind.Gift) ContinueGift(each);
            }
            Punish();
            int armies = List.Count;
            for (int i = 0; i < armies; i++) Advance(List[i]);
            for (int i = 0; i < List.Count; i++) // the list grows meanwhile
                if (IsTime(List[i])) Happen(List[i]);
        }

        private bool IsTime(ScenarioEvent each)
        {
            if (each.IsActive || each.Trigger is not (EventTrigger.Once or EventTrigger.Recurring or EventTrigger.RequestCopy or EventTrigger.Copy)) return false;
            int late = Now - (each.Year * SavedCity.MonthsPerYear + each.Month);
            return each.Trigger == EventTrigger.Once ? late == 0 : late >= 0;
        }

        /// <summary>Months since the scenario began.</summary>
        private int Now
        {
            get
            {
                int start = _city.Scenario.StartYear, now = _city.CurrentYear;
                int years = now - start - (start < 0 && now > 0 ? 1 : 0); // there is no year 0
                return years * SavedCity.MonthsPerYear + _city.CurrentMonth;
            }
        }

        private void Happen(ScenarioEvent each)
        {
            // Armies and earthquakes come on their own.
            if (each.Kind is EventKind.None or EventKind.Invasion or EventKind.Earthquake) return;

            bool isOver = true;
            switch (each.Kind)
            {
                case EventKind.Request when each.IsForTroops:
                    CallTroops(each);
                    isOver = false;
                    break;
                case EventKind.Request:
                    Ask(each);
                    isOver = false;
                    break;
                case EventKind.Gift:
                    each.IsActive = true;
                    each.State    = (EventState)GiftState.New;
                    Offer(each);
                    isOver = false;
                    break;
                case EventKind.KingdomRises or EventKind.KingdomFalls:
                    if (each.Kind == EventKind.KingdomFalls) ratings.Blame(each.Amount);
                    ratings.ChangeKingdom(each.Kind == EventKind.KingdomRises ? each.Amount : -each.Amount);
                    Tell(each);
                    break;
                case EventKind.DemandRises or EventKind.DemandFalls:
                    ChangeDemand(each);
                    break;
                case EventKind.PriceRises or EventKind.PriceFalls:
                    ChangePrice(each);
                    break;
                case EventKind.SeaTradeProblem or EventKind.LandTradeProblem:
                    StopTrade(each);
                    break;
                case EventKind.WagesRise or EventKind.WagesFall:
                    ChangeWages(each);
                    break;
                case EventKind.BadWater:
                    _city.Health = Math.Max(0, _city.Health - BadWaterHarm.First(harm => _city.Health > harm.Health).Loss);
                    Tell(each);
                    break;
                case EventKind.MineCollapse:
                    if (LoseOne(BuildingCatalog.GoldMine) is { } mine) Tell(each, "initial_announcement", GiftAnswer.None, place: mine);
                    break;
                case EventKind.ClayPitFlood:
                    if (LoseOne(BuildingCatalog.ClayPit) is { } pit) AnnouncedAt?.Invoke(FloodedPit, pit);
                    break;
                case EventKind.FailedFlood or EventKind.PerfectFlood:
                    int change = scene.Random.Next(LeastFloodChange, MostFloodChange + 1) * FloodChange;
                    flood.Improve(each.Kind == EventKind.PerfectFlood ? change : -change);
                    Tell(each);
                    break;
                case EventKind.CrimeWave:
                    crime.Break(each.Amount);
                    Announced?.Invoke(WaveOfCrime);
                    break;
                case EventKind.Message:
                    Tell(each);
                    break;
                case EventKind.CityStatus:
                    ChangeCity(each);
                    break;
            }

            Settle(each);
            if (isOver) Follow(each, each.OnCompleted);
        }

        /// <summary>What happened is over, or happens again some years later. The year of a request for troops is needed until its deadline.</summary>
        private void Settle(ScenarioEvent each)
        {
            if (each.Trigger == EventTrigger.Recurring && !each.IsForTroops)
            {
                int now = Now / SavedCity.MonthsPerYear;
                each.RollYear(scene.Random);
                each.Year = now + Math.Max(1, each.Year);
            }
            else each.Trigger = EventTrigger.Spent;
        }

        /// <summary>Has an event happen because of another, right away or some months later.</summary>
        private void Follow(ScenarioEvent cause, int number)
        {
            if (!List.Has(number) || List[number].Trigger != EventTrigger.OnlyByEvent || List.Add(cause.Number) is not { } copy) return;
            copy.CopyFrom(List[number]); // the original stays, to happen again
            copy.Roll(scene.Random);
            int when = Now + Math.Max(0, copy.Year);
            (copy.Year, copy.Month) = (when / SavedCity.MonthsPerYear, when % SavedCity.MonthsPerYear);
            copy.Trigger   = copy.Kind == EventKind.Request ? EventTrigger.RequestCopy : EventTrigger.Copy;
            copy.State     = EventState.New;
            copy.IsActive  = copy.IsOverdue = false;
            copy.Notices   = 0;
            copy.Parent    = cause.Number;
            // Not only the turn of the month causes events, so those with no delay cannot wait for it. The limit is for chains with no end.
            if (when > Now || _chained >= LongestChain) return;
            _chained++;
            Happen(copy);
            _chained--;
        }

        // ---- Invasions

        /// <summary>An army is announced when its event begins, and then as it gets closer, until it arrives.</summary>
        private void Advance(ScenarioEvent army)
        {
            if (army.Kind != EventKind.Invasion || army.Trigger is not (EventTrigger.Once or EventTrigger.Recurring or EventTrigger.Copy)) return;
            int begun = Now - (army.Year * SavedCity.MonthsPerYear + army.Month), left = army.Months - begun;
            if (begun < 0) return;
            if (left < 0) // it was missed, in games saved before there were armies
            {
                Settle(army);
                return;
            }
            if (army.Item == (int)ArmyKind.Pharaoh || army.Item == (int)ArmyKind.Egyptian)
                if (IsFromDisfavor(army) && _city.Kingdom >= Forgiven)
                {
                    Announced?.Invoke(ArmyRecalled);
                    army.Trigger = EventTrigger.Spent;
                    return;
                }
            if (left > 0)
            {
                army.MonthsLeft = left;
                if ((army.Notices & FirstNotice) == 0 && left > 1) Notify(FirstNotice, "initial_announcement");
                else if (Reminders.FirstOrDefault(each => each.Months == left) is { Text: not null } reminder && (army.Notices & reminder.Bit) == 0) Notify(reminder.Bit, reminder.Text);
                return;
            }

            army.MonthsLeft = 0;
            if (army.IsByRiver && fleets.Arrive(army) || invasions.Arrive(army)) Tell(army, "city_attacked_alert", GiftAnswer.None, invasions.LastOf(army.Number));
            army.Notices = 0;
            Settle(army);
            Follow(army, army.OnCompleted);

            void Notify(int bit, string text)
            {
                army.Notices |= bit;
                Tell(army, text);
            }
        }

        /// <summary>The soldiers of an army that came by the river are on land.</summary>
        public void Disembark(int number)
        {
            if (List.Has(number) && List[number] is { Kind: EventKind.Invasion } army) Tell(army, "disembarked_alert");
        }

        private bool IsFromDisfavor(ScenarioEvent army) => List.Has(army.Parent) && (List[army.Parent].Trigger & EventTrigger.KingdomFavor) != 0;

        /// <summary>When the kingdom has lost all its respect for the city, it sends an army, once.</summary>
        private void Punish()
        {
            if (_city.Kingdom > 0) return;
            if (List.All.Where(each => each is { Kind: EventKind.Invasion, Trigger: EventTrigger.KingdomFavor }).Select(each => (ScenarioEvent?)each).FirstOrDefault() is not { } army
                || List.Add(army.Number) is not { } copy) return;
            copy.CopyFrom(army);
            copy.Roll(scene.Random);
            (copy.Year, copy.Month) = (Now / SavedCity.MonthsPerYear, Now % SavedCity.MonthsPerYear);
            copy.Trigger = EventTrigger.Copy;
            copy.Parent  = army.Number;
            copy.Notices = 0;
            army.Trigger = EventTrigger.KingdomFavor | EventTrigger.Spent;
        }

        // ---- Requests

        public bool CanAnswer(ScenarioEvent request) => StockFor(request) >= AmountOf(request);

        /// <summary>What the city has of what is asked for: deben, or what is in the storage yards.</summary>
        public int StockFor(ScenarioEvent request) => request.Item == EventItems.Deben ? _city.Funds : storage.StockFor(StoreUsers.Requests, request.Item);

        public static int AmountOf(ScenarioEvent request) => request.Item == EventItems.Deben ? request.Amount : request.Amount * Commerce.Load;

        private void Ask(ScenarioEvent request)
        {
            request.IsActive     = true;
            request.IsOverdue    = false;
            request.State        = EventState.Asked;
            request.WasToldReady = CanAnswer(request);
            request.MonthsLeft   = request.Months;
            Tell(request, "initial_announcement");
        }

        /// <summary>A month of a request passes.</summary>
        private void Continue(ScenarioEvent request)
        {
            request.MonthsLeft = Math.Max(0, request.MonthsLeft - 1);
            switch (request.State)
            {
                case EventState.Sent or EventState.SentLate when request.MonthsLeft == 0:
                    bool isLate = request.State == EventState.SentLate;
                    request.State    = EventState.Received;
                    request.IsActive = false;
                    Follow(request, isLate ? request.OnTooLate : request.OnCompleted);
                    return;
                case EventState.Sent or EventState.SentLate: return;
                case EventState.Overdue when request.MonthsLeft == 0:
                    request.State    = EventState.Failed;
                    request.IsActive = false;
                    Follow(request, request.OnRefused);
                    return;
                case EventState.New or EventState.Asked when request.MonthsLeft == ReminderMonths:
                    Tell(request, "reminder");
                    break;
                case EventState.New or EventState.Asked when request.MonthsLeft == 0:
                    request.MonthsLeft = OverdueMonths;
                    request.State      = EventState.Overdue;
                    request.IsOverdue  = true;
                    ratings.ChangeKingdom(-OverduePenalty);
                    ratings.Blame(OverduePenalty);
                    Tell(request, "overdue");
                    break;
            }
            TellReady(request);
        }

        /// <summary>Tells of the requests that can be answered now, without waiting for the month to turn.</summary>
        public void TellReady()
        {
            foreach (var request in Requests.ToArray()) TellReady(request);
        }

        private void TellReady(ScenarioEvent request)
        {
            if (request.WasToldReady || !CanAnswer(request)) return;
            request.WasToldReady = true;
            Ready?.Invoke(request);
        }

        /// <summary>Sends what a request asks for. False if there is not enough of it.</summary>
        public bool Answer(int number)
        {
            if (Requests.All(each => each.Number != number) || !CanAnswer(List[number])) return false;
            var request = List[number];
            int amount  = AmountOf(request);
            if (request.Item == EventItems.Deben)
            {
                _city.Funds -= amount;
                _city.Accounts.Add(Entry.Requests, amount);
            }
            else
                storage.TakeFromYards(StoreUsers.Requests, request.Item, amount);
            request.State      = request.IsOverdue ? EventState.SentLate : EventState.Sent;
            request.MonthsLeft = scene.Random.Next(LongestTravel) + 1;
            return true;
        }

        // ---- Requests for troops

        // Of the strength that was left over, in percent, and how many of the winners die.
        private static readonly (int Below, int Losses)[] LossesOfWinners = [(10, 70), (25, 50), (50, 25), (75, 15), (100, 10), (int.MaxValue, 5)];

        /// <summary>The requests for troops that the player knows about and are not over.</summary>
        public IEnumerable<ScenarioEvent> Battles => List.All.Where(each => each.IsForTroops && each is { IsActive: true, Troops: not TroopState.Over });

        private void CallTroops(ScenarioEvent request)
        {
            (request.IsActive, request.Troops, request.MonthsLeft) = (true, TroopState.Waiting, request.Months);
            Tell(request, "initial_announcement");
        }

        private int MonthsToDeadline(ScenarioEvent request) => request.Year * SavedCity.MonthsPerYear + request.Month + request.Months - Now;

        /// <summary>Months in which troops may still leave and arrive in time.</summary>
        public int MonthsToLeave(ScenarioEvent battle) => Math.Max(0, MonthsToDeadline(battle) - _city.Commerce.MonthsTo(battle.Route));

        /// <summary>What the player is told: there is some time to spare.</summary>
        private int MonthsToSend(ScenarioEvent request) =>
            Math.Max(1, MonthsToDeadline(request) - _city.Commerce.MonthsTo(request.Route) - request.FirstReminder + UsualReminder);

        /// <summary>A month of a request for troops. The battle is on its last day, whenever they left.</summary>
        private void ContinueBattle(ScenarioEvent request)
        {
            int left = MonthsToDeadline(request);
            if (left <= 0 && request.Troops is TroopState.Waiting or TroopState.Away)
            {
                Decide(request);
                return;
            }
            switch (request.Troops)
            {
                case TroopState.Waiting:
                    int spare = left - _city.Commerce.MonthsTo(request.Route);
                    if (spare == request.FirstReminder) Tell(request, "first_reminder");
                    else if (spare == request.LastReminder) Tell(request, "last_reminder");
                    break;
                case TroopState.Away:
                    request.MonthsLeft = Math.Max(1, request.MonthsLeft - 1);
                    break;
                case TroopState.Winners or TroopState.Latecomers:
                    if (--request.MonthsLeft >= 1) break;
                    Announced?.Invoke(request.Troops == TroopState.Winners ? WinnersAreBack : LatecomersAreBack);
                    navy.Return(request.Number);
                    army.Return(request.Number);
                    Close(request, request.Troops == TroopState.Winners ? Completed : TooLate);
                    break;
            }
        }

        private void Decide(ScenarioEvent request)
        {
            int way = _city.Commerce.MonthsTo(request.Route);
            if (request.Troops == TroopState.Waiting) End(Refused, request.OnRefused);
            else if (request.MonthsLeft > MonthsTooFar) TurnBack(TroopState.Latecomers, request.OnTooLate);
            else if (Fight(request)) TurnBack(TroopState.Winners, request.OnCompleted);
            else End(Defeated, request.OnDefeat);

            void End(int outcome, int next)
            {
                Close(request, outcome);
                Follow(request, next);
            }

            void TurnBack(TroopState state, int next)
            {
                (request.Troops, request.MonthsLeft) = (state, Math.Max(1, way - request.MonthsLeft));
                Follow(request, next);
            }
        }

        /// <summary>The troops against what was asked for. Seth may give them the victory.</summary>
        private bool Fight(ScenarioEvent request)
        {
            int strength = army.StrengthAt(request.Number) + navy.StrengthAt(request.Number), spare = strength - request.Amount;
            bool isBlessed = _city.MonthsOf(DivineEffect.ProtectsSoldiers) > 0;
            if (isBlessed) _city.SetMonthsOf(DivineEffect.ProtectsSoldiers, 0);
            bool isWon = isBlessed || spare >= 0;
            int losses = isBlessed ? 0 : isWon ? LossesOfWinners.First(each => spare * 100 / Math.Max(1, strength) < each.Below).Losses : AllDie;
            navy.Lose(request.Number, losses);
            army.Lose(request.Number, losses);
            return isWon;
        }

        /// <summary>It keeps how it ended in the months left, which nothing else needs, to tell what it caused later.</summary>
        private static void Close(ScenarioEvent request, int outcome) =>
            (request.Troops, request.IsActive, request.MonthsLeft) = (TroopState.Over, false, -1 - outcome);

        public bool IsBySea(ScenarioEvent battle) => _city.Commerce.IsBySea(battle.Route);

        /// <summary>
        /// Sends the companies and the warships chosen by the player to the first battles that wait for them, one by land and one by sea.
        /// False if there is nobody or nowhere to go.
        /// </summary>
        public bool SendTroops()
        {
            bool isAnyoneSent = false;
            foreach (bool isBySea in new[] { false, true })
                foreach (var each in Battles.Where(each => each.Troops == TroopState.Waiting && IsBySea(each) == isBySea).Take(1).ToArray())
                {
                    var request = each;
                    bool isSent = army.Depart(request.Number, isBySea);
                    if (isBySea) isSent = navy.Depart(request.Number);
                    if (!isSent) continue;
                    (request.Troops, request.MonthsLeft) = (TroopState.Away, _city.Commerce.MonthsTo(request.Route));
                    isAnyoneSent = true;
                }
            return isAnyoneSent;
        }

        /// <summary>The worst that is known about armies on the way here or already in the city.</summary>
        public Threat Threat
        {
            get
            {
                var here = _city.AllCompanies().Where(company => company is { IsArmy: true, IsOurs: false }).ToArray();
                if (here.Any(company => List.Has(company.Event) && List[company.Event].Item == (int)ArmyKind.Pharaoh)) return Threat.Pharaoh;
                if (here.Length > 0) return Threat.Here;
                return List.All.Any(each => each.Kind == EventKind.Invasion && each.Trigger is EventTrigger.Once or EventTrigger.Recurring or EventTrigger.Copy
                    && Now >= each.Year * SavedCity.MonthsPerYear + each.Month) ? Threat.Coming : Threat.None;
            }
        }

        // ---- Gifts

        private void ContinueGift(ScenarioEvent gift)
        {
            var state = (GiftState)gift.State;
            if (state is GiftState.Offered or GiftState.OfferedAgain or GiftState.OfferedLast) // the game was saved before the answer
            {
                gift.State = (EventState)(state - 1);
                Offer(gift);
                return;
            }
            if (state is not (GiftState.OfferAgain or GiftState.OfferLast)) return;
            gift.MonthsLeft = Math.Max(0, gift.MonthsLeft - 1);
            if (gift.MonthsLeft == 0) Offer(gift);
        }

        /// <summary>Offers a gift. If less than half of it fits, it comes again next month, up to three times.</summary>
        private void Offer(ScenarioEvent gift)
        {
            var  state   = (GiftState)gift.State;
            bool isLast  = state == GiftState.OfferLast, isMoney = gift.Item == EventItems.Deben;
            int  room    = isMoney ? gift.Amount : Store(gift.Item, gift.Amount * Commerce.Load, isTrial: true) / Commerce.Load;
            if (room >= gift.Amount)
            {
                TellGift(gift, isMoney ? "cash_granted" : "granted", GiftAnswer.Accept | GiftAnswer.Refuse);
                gift.State = (EventState)(state + 1);
            }
            else if (room >= gift.Amount / 2)
            {
                TellGift(gift, isLast ? "last_chance" : "partial_space", GiftAnswer.Accept | GiftAnswer.Postpone | GiftAnswer.Refuse);
                gift.State = (EventState)(state + 1);
            }
            else if (isLast) Finish(gift, "forfeited", gift.OnTooLate);
            else
            {
                TellGift(gift, "insufficient_space", GiftAnswer.None);
                Postpone(gift, state == GiftState.New ? GiftState.OfferAgain : GiftState.OfferLast);
            }
        }

        private static void Postpone(ScenarioEvent gift, GiftState state) => (gift.State, gift.MonthsLeft) = ((EventState)state, 1);

        /// <summary>Answers an offer. False if the gift is not waiting for that.</summary>
        public bool Answer(int number, GiftAnswer answer)
        {
            if (!List.Has(number) || List[number] is not { Kind: EventKind.Gift, IsActive: true } gift) return false;
            var state = (GiftState)gift.State;
            if (state is not (GiftState.Offered or GiftState.OfferedAgain or GiftState.OfferedLast)) return false;
            switch (answer)
            {
                case GiftAnswer.Accept when gift.Item == EventItems.Deben:
                    _city.Funds += gift.Amount;
                    Finish(gift, "cash_accepted", gift.OnCompleted);
                    return true;
                case GiftAnswer.Accept:
                    Store(gift.Item, gift.Amount * Commerce.Load, isTrial: false);
                    Finish(gift, "accepted", gift.OnCompleted);
                    return true;
                case GiftAnswer.Refuse:
                    Finish(gift, "refused", gift.OnRefused);
                    return true;
                case GiftAnswer.Postpone when state == GiftState.OfferedLast:
                    Finish(gift, "forfeited", gift.OnTooLate);
                    return true;
                case GiftAnswer.Postpone:
                    Postpone(gift, state == GiftState.Offered ? GiftState.OfferAgain : GiftState.OfferLast);
                    TellGift(gift, "postponed", GiftAnswer.None);
                    return true;
                default: return false;
            }
        }

        private void Finish(ScenarioEvent gift, string text, int next)
        {
            gift.State    = (EventState)GiftState.Done;
            gift.IsActive = false;
            TellGift(gift, text, GiftAnswer.None);
            Follow(gift, next);
        }

        /// <summary>Puts goods in the granaries and storage yards that take them, or only tells how much would fit.</summary>
        private int Store(int resource, int amount, bool isTrial)
        {
            int stored = 0;
            foreach (var each in _city.Buildings().Where(b => Storage.Has(b) && storage.CanStore(b, resource)).ToArray())
            {
                var building = each;
                int left     = amount - stored;
                stored += isTrial ? Math.Min(left, storage.RoomFor(building, resource)) : storage.Add(building, resource, left);
            }
            return stored;
        }

        // ---- Trade

        private TradeCity? CityOf(ScenarioEvent each) => each.Route <= 0 ? null
            : _city.Commerce.Cities.Where(city => city.InUse && city.Kind != CityKind.Ours && city.Route == each.Route).Select(city => (TradeCity?)city).FirstOrDefault();

        /// <summary>A city trades more or less of something in a year. Only those with an open route tell.</summary>
        private void ChangeDemand(ScenarioEvent each)
        {
            if (CityOf(each) is not { } city || !city.Buys(each.Item) && !city.Sells(each.Item)) return;
            int quota = _city.Commerce.UsualQuotaOf(city, each.Item);
            int next  = each.Kind == EventKind.DemandRises
                ? Commerce.QuotaSteps.Where(step => step > quota).DefaultIfEmpty(quota).Min() : Commerce.QuotaSteps.Where(step => step < quota).DefaultIfEmpty(quota).Max();
            if (next == quota) return;
            _city.Commerce.SetQuota(city, each.Item, next);
            if (city.IsOpen) Tell(each);
        }

        private void ChangePrice(ScenarioEvent each)
        {
            var (buyer, seller) = _city.Commerce.PriceOf(each.Item);
            int change = each.Kind == EventKind.PriceRises ? each.Amount : -each.Amount;
            if (change < 0 && seller <= 0) return;
            _city.Commerce.SetPrice(each.Item, seller + change <= 0 ? (CheapestBuyer, 0) : (buyer + change, seller + change));
            Tell(each);
        }

        private void ChangeCity(ScenarioEvent each)
        {
            if (CityOf(each) is not { } city) return;
            CityKind? next = (each.Change, city.Kind) switch
            {
                (CityChange.NewRoute, CityKind.Pharaoh)  => CityKind.PharaohTrading,
                (CityChange.NewRoute, CityKind.Egyptian) => CityKind.EgyptianTrading,
                (CityChange.NewRoute, CityKind.Foreign)  => CityKind.ForeignTrading,
                // The same scenarios give the route back later, as a new one.
                (CityChange.LostRoute or CityChange.Siege, CityKind.PharaohTrading)  => CityKind.Pharaoh,
                (CityChange.LostRoute or CityChange.Siege, CityKind.EgyptianTrading) => CityKind.Egyptian,
                (CityChange.LostRoute or CityChange.Siege, CityKind.ForeignTrading)  => CityKind.Foreign,
                (CityChange.Falls, CityKind.EgyptianTrading)    => CityKind.ForeignTrading,
                (CityChange.Falls, CityKind.Egyptian)           => CityKind.Foreign,
                (CityChange.Conquered, CityKind.ForeignTrading) => CityKind.EgyptianTrading,
                (CityChange.Conquered, CityKind.Foreign)        => CityKind.Egyptian,
                _ => null,
            };
            if (next is not { } kind) return;
            _city.Commerce.ChangeKind(city, kind);
            Tell(each);
        }

        // ---- Misfortunes

        /// <summary>Traders stop coming, if there were any.</summary>
        private void StopTrade(ScenarioEvent each)
        {
            bool isBySea = each.Kind == EventKind.SeaTradeProblem;
            if (!_city.Commerce.Partners.Any(city => city.IsOpen && city.IsBySea == isBySea)) return;
            _city.SetTradeDelay(isBySea, DaysOfStorm);
            Tell(each);
        }

        private void ChangeWages(ScenarioEvent each)
        {
            int next = _city.UsualWages + (each.Kind == EventKind.WagesRise ? each.Amount : -each.Amount);
            int offered = next + TempleComplexes.ExpectedWages(_city) - _city.UsualWages;
            if (each.Kind == EventKind.WagesRise ? offered > HighestWages : offered < LowestWages) return;
            _city[PeopleFact.UsualWages] = next;
            Tell(each);
        }

        /// <summary>The first building of a type falls. False if there is none.</summary>
        /// <summary>One of these buildings is lost. Returns where it was, or null if there was none.</summary>
        private (int X, int Y)? LoseOne(int type)
        {
            if (_city.Buildings().Where(b => b.InUse && b.Type == type).Select(b => (Building?)b).FirstOrDefault() is not { } building) return null;
            var place = (building.X, building.Y);
            fires.Raze(building);
            return place;
        }

        // ---- News

        private EventFacts FactsOf(ScenarioEvent each) => new(each.Item, each.Amount, each.IsForTroops ? MonthsToSend(each) : each.MonthsLeft, CityOf(each)?.Name ?? -1);

        private static string SideOf(ScenarioEvent each) => each.IsFromPharaoh ? "_P" : "_C";

        private Phrase PhraseOf(ScenarioEvent each) => each.Kind switch
        {
            EventKind.Request when each.IsForTroops => each.Request == RequestKind.CityUnderAttack
                ? new Phrase("egyptian_city_attacked", SideOf(each), 0, 0) : new Phrase("distant_battle", SideOf(each), 4, 1),
            EventKind.Request      => RequestPhrase(each),
            EventKind.Invasion     => (ArmyKind)each.Item switch
            {
                ArmyKind.Pharaoh  => new Phrase("pharaoh_attacks_you", "", 32, 16),
                ArmyKind.Egyptian => new Phrase("eg_city_attacks_you", "", 33, 17),
                ArmyKind.Bedouin  => new Phrase("bedouin_attacks_you", "", 50, -1),
                _                 => new Phrase("foreign_army_attacks_you", "", 34, 18),
            },
            EventKind.Gift         => new Phrase("gift", SideOf(each), GiftCause, GiftEffect),
            EventKind.KingdomRises => new Phrase("rating_change", "_I", 35, 19),
            EventKind.KingdomFalls => new Phrase("rating_change", "_D", 36, 20),
            EventKind.DemandRises  => new Phrase("demand_change", "_I", 37, 21),
            EventKind.DemandFalls  => new Phrase("demand_change", "_D", 38, 22),
            EventKind.PriceRises   => new Phrase("price_change", "_I", 39, 23),
            EventKind.PriceFalls   => new Phrase("price_change", "_D", 40, 24),
            EventKind.SeaTradeProblem  => new Phrase("stormy_seas", "", 44, 29),
            EventKind.LandTradeProblem => new Phrase(_city.Scenario.Climate == Desert ? "sandstorm" : "landslide", "", 45, 30),
            EventKind.WagesRise        => new Phrase("wage_change", "_I", 41, 25),
            EventKind.WagesFall        => new Phrase("wage_change", "_D", 42, 26),
            EventKind.BadWater         => new Phrase("bad_water", "", 46, 31),
            EventKind.Earthquake       => new Phrase("earthquake", "", 43, 27),
            EventKind.MineCollapse     => new Phrase("goldmine_cavein", "", 47, 32),
            EventKind.FailedFlood      => new Phrase("flood_fails", "", 48, 33),
            EventKind.PerfectFlood     => new Phrase("perfect_flood", "", 49, 34),
            EventKind.Message          => each.Message switch
            {
                MessageKind.CitySaved  => new Phrase("eg_city_saved", "", 28, 12),
                MessageKind.BattleWon  => new Phrase("battle_won", "", 29, 13),
                MessageKind.BattleLost => new Phrase("battle_lost", "", 30, 14),
                _                      => new Phrase("acknowledgement", "", 31, 15),
            },
            EventKind.CityStatus   => each.Change switch
            {
                CityChange.Falls     => new Phrase("eg_city_falls", "", 23, 7),
                CityChange.Conquered => new Phrase("foreign_city_conquered", "", 24, 8),
                CityChange.NewRoute  => new Phrase("route_opened", "", 25, 9),
                CityChange.LostRoute => new Phrase("route_closed", "", 26, 10),
                _                    => new Phrase("siege", "", 27, 11),
            },
            _ => new Phrase("", "", -1, -1),
        };

        private static Phrase RequestPhrase(ScenarioEvent each)
        {
            int order = Math.Max(0, Array.IndexOf(RequestOrder, each.Request));
            return new Phrase(RequestNames[(int)RequestOrder[order]], SideOf(each), FirstRequestCause + order * 3, FirstRequestEffect + order);
        }

        public void TellQuake(ScenarioEvent quake, (int X, int Y) place) => Tell(quake, "initial_announcement", GiftAnswer.None, place: place);
        private void Tell(ScenarioEvent each, string text = "initial_announcement") => Tell(each, text, GiftAnswer.None);
        private void TellGift(ScenarioEvent gift, string text, GiftAnswer answers) => Tell(gift, text, answers);

        private void Tell(ScenarioEvent each, string text, GiftAnswer answers, Company? army = null, (int X, int Y)? place = null)
        {
            var phrase = PhraseOf(each);
            var (reason, facts) = ReasonOf(each, phrase);
            Told?.Invoke(new EventNews($"{phrase.Name}_title{phrase.Side}", $"{phrase.Name}_{text}{phrase.Side}", reason, FactsOf(each), facts, each.Number, answers,
                army?.Invasion ?? 0, place ?? army?.Post));
        }

        /// <summary>Events say what led to them, if one of the others did. If not, they have a reason of their own.</summary>
        private (string Phrase, EventFacts Facts) ReasonOf(ScenarioEvent each, Phrase phrase)
        {
            if (each.Kind == EventKind.Invasion && IsFromDisfavor(each)) return ($"{phrase.Name}_because_of_low_favor", FactsOf(each));
            var own = ($"{phrase.Name}_no_reason{phrase.Side}_{Because}", FactsOf(each));
            if (each.Trigger is not (EventTrigger.Copy or EventTrigger.RequestCopy or EventTrigger.Spent) || !List.Has(each.Parent)) return own;
            var cause       = List[each.Parent];
            var causePhrase = PhraseOf(cause);
            if (causePhrase.Cause < 0) return own;

            int outcome = OutcomeOf(cause, each);
            int written = cause.ReasonFor(outcome);
            int link    = written <= 2 ? written : reasons?.For(CauseRow(cause, causePhrase, outcome), phrase.Effect) ?? 0;
            string? how = link switch { 0 => Because, 1 => ByTheWay, 2 => Although, _ => null };
            if (how == null) return own;

            string name = cause.Kind switch
            {
                EventKind.Request => outcome switch { Completed => "comply_", TooLate => "too_late_", Defeated => "lost_battle_", _ => "refuse_" },
                EventKind.Gift    => outcome switch { Completed => "accepted_", TooLate => "forfeited_", _ => "refused_" },
                _                 => "",
            };
            return ($"{causePhrase.Name}_{name}reason{causePhrase.Side}_{how}", FactsOf(cause));
        }

        /// <summary>The table has a line for each outcome of requests and gifts, in different orders.</summary>
        private int CauseRow(ScenarioEvent cause, Phrase phrase, int outcome) => phrase.Cause + cause.Kind switch
        {
            EventKind.Request when cause.IsForTroops => outcome switch { Completed => 0, Defeated => 1, TooLate => 2, _ => 3 },
            EventKind.Request => outcome switch { Completed => 0, TooLate => 1, _ => 2 },
            EventKind.Gift    => outcome switch { Refused => 0, TooLate => 1, _ => 2 },
            _                 => 0,
        };

        private int OutcomeOf(ScenarioEvent cause, ScenarioEvent effect)
        {
            if (cause.IsForTroops)
                return cause.Troops switch { TroopState.Latecomers => TooLate, TroopState.Over => -1 - cause.MonthsLeft, _ => Completed };
            if (cause.Kind == EventKind.Request)
                return cause.State == EventState.Failed ? Refused : cause.IsOverdue ? TooLate : Completed;
            // A gift does not keep how it ended, but each ending leads to its own event.
            if (cause.Kind != EventKind.Gift || Leads(cause.OnCompleted)) return Completed;
            return Leads(cause.OnRefused) ? Refused : Leads(cause.OnTooLate) ? TooLate : Completed;

            bool Leads(int number) => List.Has(number) && List[number].Kind == effect.Kind;
        }
    }
}
