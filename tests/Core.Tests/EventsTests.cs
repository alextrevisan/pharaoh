using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class EventsTests
{
    private const int Size = 40, Barley = 14, Papyrus = 23, Neighbor = 1, Stranger = 2, YardRow = 11;
    private const int Item = 4, Amount = 12, Year = 20, Route = 28, Completed = 36, Refused = 38, Trigger = 40, Months = 44, TooLate = 82, Subtype = 96;

    private static readonly BuildingModels Models = BuildingModels.Parse("72,Storage Yard,{,50,-5,2,2,3,6,0,0,0,0,}\n");

    private readonly SavedCity _city;
    private readonly Storage _storage;
    private readonly Events _events;
    private readonly Building _yard;
    private readonly List<EventNews> _news = [];

    public EventsTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[75].AsSpan(44), Size);
        BitConverter.TryWriteBytes(file[37], -100);
        City(file, Neighbor, CityKind.EgyptianTrading, isOpen: true);
        City(file, Stranger, CityKind.Foreign, isOpen: false);
        _city = SavedCity.From(file)!;
        _city.Ratings.Kingdom = 50;
        _city.Funds = 1000;

        var scene = new CityScene(_city, Models, new Random(1));
        var walking = new Walking(scene);
        _storage = new Storage(scene);
        _yard    = _city.BuildingStore.New()!.Value;
        _yard.Create(BuildingCatalog.StorageYard, 20, YardRow, 1, _city.Map);
        _storage.Build(_yard);
        var yard = _yard;
        yard.Workers = 6;
        var combat    = new Combat(scene, walking, FigureModels.Default);
        var invasions = new Invasions(scene, walking, combat, new Fires(scene, walking));
        var army = new Army(scene, walking, combat);
        _events = new Events(scene, _storage, new Ratings(scene, new Finance(scene)), new Fires(scene, walking), new Flood(scene), new Crime(scene, walking),
            invasions, new Fleets(scene, walking, combat, invasions),
            army, new Navy(scene, walking, combat, new Shipwrights(scene, walking, combat), army), EventReasons.Parse(Row(8, 0) + Row(9, 1) + Row(10, 2)));
        _events.Told += _news.Add;
    }

    /// <summary>A line of the table of reasons, where the changes of standing in the kingdom are the 20th and 21st.</summary>
    private static string Row(int cause, int link) => $"{cause},Cause - outcome,{{,{string.Concat(Enumerable.Repeat("3,", 19))}{link},{link},3,}},,\r\n";

    private static void City(SaveFile file, int number, CityKind kind, bool isOpen)
    {
        var record = file[50].AsSpan(number * 106, 106);
        (record[0], record[2], record[3], record[4], record[5]) = (1, (byte)kind, (byte)(30 + number), (byte)number, isOpen ? (byte)1 : (byte)0);
        record[6 + Papyrus] = 1;
        BitConverter.TryWriteBytes(file[114].AsSpan((number * Commerce.Resources + Papyrus) * 4), (ushort)25);
    }

    /// <summary>Adds an event of the first year. The values are the ones of the record that matter.</summary>
    private ScenarioEvent Add(EventKind kind, int month, params (int At, int Value)[] values)
    {
        var added  = _city.Events.Add(-1)!.Value;
        var record = _city.File[136].AsSpan(4 + added.Number * 124, 124);
        (record[2], record[3]) = ((byte)kind, (byte)month);
        foreach (int at in new[] { Item, Amount, Year, Route })
            for (int i = 1; i < 4; i++) Set(record, at + i * 2, -1);
        foreach (int at in new[] { Completed, Refused, TooLate, 84, 52 }) Set(record, at, -1);
        record.Slice(106, 4).Fill(6);
        foreach (var (at, value) in values)
            if (at == Subtype) record[at] = (byte)value;
            else
            {
                Set(record, at, value);
                if (at is Item or Amount or Year or Route) Set(record, at + 2, value);
            }
        return added;

        static void Set(Span<byte> record, int at, int value) => BitConverter.TryWriteBytes(record[at..], (short)value);
    }

    private void PassMonths(int months)
    {
        for (int i = 0; i < months; i++)
        {
            while (_city.Clock.Advance() is not (TimePassed.Month or TimePassed.Year)) { }
            _events.TurnMonth();
        }
    }

    private ScenarioEvent Request(params (int At, int Value)[] more) =>
        Add(EventKind.Request, 2, [(Item, Barley), (Amount, 5), (Route, Neighbor), (Months, 8), .. more]);

    [Fact]
    public void EventsWaitForTheirMonth()
    {
        Add(EventKind.KingdomRises, 2, (Amount, 7));
        PassMonths(1);
        Assert.Empty(_news);
        PassMonths(1);
        Assert.Equal(57, _city.Ratings.Kingdom);
        Assert.Equal(("rating_change_title_I", "rating_change_no_reason_I_A"), (_news.Single().Title, _news.Single().Reason));
        PassMonths(24);
        Assert.Equal(57, _city.Ratings.Kingdom); // only once
    }

    [Fact]
    public void SomeEventsComeBack()
    {
        var each   = Add(EventKind.KingdomFalls, 2, (Amount, 3), (Trigger, (int)EventTrigger.Recurring));
        var record = _city.File[136].AsSpan(4 + each.Number * 124);
        foreach (var (at, value) in new[] { (22, -1), (24, 2), (26, 3) }) BitConverter.TryWriteBytes(record[at..], (short)value); // every two years
        PassMonths(2);
        Assert.Equal((47, 2), (_city.Ratings.Kingdom, each.Year));
        PassMonths(23);
        Assert.Equal(47, _city.Ratings.Kingdom);
        PassMonths(1);
        Assert.Equal((44, 4), (_city.Ratings.Kingdom, each.Year));
    }

    [Fact]
    public void ARequestIsAnsweredWithGoodsOfTheYards()
    {
        var reward  = Add(EventKind.KingdomRises, 0, (Amount, 9), (Trigger, (int)EventTrigger.OnlyByEvent));
        var request = Request((Completed, reward.Number));
        PassMonths(2);
        Assert.Equal(new EventFacts(Barley, 5, 8, 30 + Neighbor), _news.Single().Facts);
        Assert.Equal("general_request_initial_announcement_C", _news.Single().Text);
        Assert.Equal(request.Number, _events.Requests.Single().Number);
        Assert.False(_events.Answer(request.Number)); // there is none

        int ready = 0;
        _events.Ready += _ => ready++;
        _storage.Add(_yard, Barley, 700);
        PassMonths(2);
        Assert.Equal(1, ready);
        Assert.True(_events.Answer(request.Number));
        Assert.Equal(200, _storage.StockOf(Barley));
        Assert.Empty(_events.Requests);
        Assert.False(_events.Answer(request.Number));

        PassMonths(4); // it takes some time to get there
        Assert.Equal(59, _city.Ratings.Kingdom);
        Assert.Equal(EventTrigger.OnlyByEvent, reward.Trigger); // it was a copy that happened
        Assert.Equal("general_request_comply_reason_C_A", _news.Last().Reason);
        Assert.Equal(Barley, _news.Last().ReasonFacts.Item);
    }

    [Fact]
    public void ItIsToldOnceAndOnTheSameDayThatThereIsEnough()
    {
        Request();
        PassMonths(2);
        int ready = 0;
        _events.Ready += _ => ready++;
        _events.TellReady();
        Assert.Equal(0, ready);
        _storage.Add(_yard, Barley, 700);
        _events.TellReady();
        _events.TellReady();
        PassMonths(1);
        Assert.Equal(1, ready);
    }

    [Fact]
    public void AMessageKnowsItsRequestWhileItWaits()
    {
        var goods = Request();
        var money = Add(EventKind.Request, 2, (Item, EventItems.Deben), (Amount, 600), (Months, 12), (86, 1));
        PassMonths(2);
        var phrases = EventPhrases.Parse("PHRASE_general_request_title_C \"Request\"\nPHRASE_general_request_initial_announcement_C \"Please\"\n");
        var asked  = _city.Messages.Add(_news.First(), phrases)!.Value;
        Assert.Equal(goods.Number, _city.Messages.RequestOf(asked)?.Number);
        var enough = _city.Messages.Add(Banner.EnoughGoods, goods.Number)!.Value;
        var deben  = _city.Messages.Add(Banner.EnoughDeben, money.Number)!.Value;
        var wrong  = _city.Messages.Add(Banner.EnoughDeben, goods.Number)!.Value;
        var other  = _city.Messages.Add(111, goods.Number)!.Value; // of a building of this type
        Assert.Equal(goods.Number, _city.Messages.RequestOf(enough)?.Number);
        Assert.Equal(money.Number, _city.Messages.RequestOf(deben)?.Number);
        Assert.Null(_city.Messages.RequestOf(wrong));
        Assert.Null(_city.Messages.RequestOf(other));

        Assert.True(_events.Answer(money.Number));
        Assert.Null(_city.Messages.RequestOf(deben));
    }

    [Fact]
    public void PharaohMayAskForMoney()
    {
        var request = Add(EventKind.Request, 1, (Item, EventItems.Deben), (Amount, 600), (Months, 12), (86, 1));
        PassMonths(1);
        Assert.Equal("general_request_title_P", _news.Single().Title);
        Assert.True(_events.Answer(request.Number));
        Assert.Equal((400, 600), (_city.Funds, _city.Accounts.ThisYear(Entry.Requests)));
    }

    [Fact]
    public void IgnoredRequestsHaveAPrice()
    {
        var anger   = Add(EventKind.KingdomFalls, 0, (Amount, 6), (Year, 2), (Trigger, (int)EventTrigger.OnlyByEvent));
        var request = Request((Refused, anger.Number));
        PassMonths(4);
        Assert.Equal("general_request_reminder_C", _news.Last().Text);
        PassMonths(6);
        Assert.Equal("general_request_overdue_C", _news.Last().Text);
        Assert.Equal(47, _city.Ratings.Kingdom);
        Assert.Single(_events.Requests); // it is late, but still counts
        PassMonths(24);
        Assert.Empty(_events.Requests);
        Assert.Equal((EventState.Failed, 47), (request.State, _city.Ratings.Kingdom));
        PassMonths(2); // what comes next takes two months
        Assert.Equal(41, _city.Ratings.Kingdom);
        Assert.Equal("general_request_refuse_reason_C_C", _news.Last().Reason);
    }

    [Fact]
    public void LateAnswersHaveTheirOwnOutcome()
    {
        var late    = Add(EventKind.KingdomFalls, 0, (Amount, 1), (Trigger, (int)EventTrigger.OnlyByEvent));
        var request = Request((TooLate, late.Number));
        PassMonths(11);
        _storage.Add(_yard, Barley, 500);
        Assert.True(_events.Answer(request.Number));
        PassMonths(4);
        Assert.Equal(46, _city.Ratings.Kingdom);
        Assert.Equal("general_request_too_late_reason_C_B", _news.Last().Reason);
    }

    [Fact]
    public void RoutesAppearAndGoAway()
    {
        Add(EventKind.CityStatus, 1, (Route, Stranger), (Subtype, (int)CityChange.NewRoute));
        Add(EventKind.CityStatus, 2, (Route, Neighbor), (Subtype, (int)CityChange.LostRoute));
        Add(EventKind.CityStatus, 3, (Route, Neighbor), (Subtype, (int)CityChange.NewRoute));
        PassMonths(1);
        Assert.Equal((CityKind.ForeignTrading, false), (Find(Stranger).Kind, Find(Stranger).IsOpen)); // the player still has to pay
        PassMonths(1);
        Assert.Equal((CityKind.Egyptian, false), (Find(Neighbor).Kind, Find(Neighbor).IsOpen));
        PassMonths(1);
        Assert.Equal((CityKind.EgyptianTrading, false), (Find(Neighbor).Kind, Find(Neighbor).IsOpen));
        Assert.Equal(["route_opened_title", "route_closed_title", "route_opened_title"], _news.Select(each => each.Title));
    }

    [Fact]
    public void ACityThatStartsTradingHasTheGoodsOfTheMapOfTheKingdom()
    {
        const int linen = 17, pottery = 13, clay = 11;
        int size = _city.File[142].Length / 200;
        foreach (var (route, kind, image, made, bought) in new[] { (Neighbor, 3, 13787, pottery, Papyrus), (Stranger, 6, 13813, linen, clay) })
        {
            BitConverter.TryWriteBytes(_city.File[50].AsSpan(route * 106 + 86), (short)(route + 10));
            var place = _city.File[142].AsSpan((route + 10) * size, size);
            BitConverter.TryWriteBytes(place[12..], (short)image);
            (place[0], place[1], place[24], place[25], place[30], place[52]) = (1, 1, (byte)kind, 7, (byte)made, (byte)bought);
        }
        _city.File[50][Stranger * 106 + 6 + Papyrus] = 0;
        _city.Commerce.SetOrder(Papyrus, TradeOrder.Export);
        Add(EventKind.CityStatus, 1, (Route, Stranger), (Subtype, (int)CityChange.NewRoute));
        Add(EventKind.CityStatus, 2, (Route, Neighbor), (Subtype, (int)CityChange.LostRoute));
        PassMonths(1);
        Assert.Equal((true, false, true), (Find(Stranger).Sells(linen), Find(Stranger).Sells(clay), Find(Stranger).Buys(clay)));
        Assert.Equal((5, 13796), Place(Stranger));
        Assert.Equal(TradeOrder.Export, _city.Commerce.OrderOf(Papyrus)); // the neighbour still buys it
        PassMonths(1);
        Assert.False(Find(Neighbor).Sells(pottery) || Find(Neighbor).Buys(Papyrus));
        Assert.Equal((4, 13805), Place(Neighbor));
        Assert.Equal(TradeOrder.None, _city.Commerce.OrderOf(Papyrus));

        // Games saved without the goods get them.
        _city.File[50].AsSpan(Stranger * 106 + 6, 72).Clear();
        _city.Commerce.MendGoods();
        Assert.True(Find(Stranger).Sells(linen));

        (int, int) Place(int route) => (_city.File[142][(route + 10) * size + 24], BitConverter.ToInt16(_city.File[142], (route + 10) * size + 12));
    }

    private TradeCity Find(int route) => _city.Commerce.Cities.Single(city => city.Route == route);

    [Fact]
    public void DemandGoesByStepsInTheCityOfTheEvent()
    {
        Add(EventKind.DemandRises, 1, (Item, Papyrus), (Route, Neighbor));
        Add(EventKind.DemandRises, 2, (Item, Papyrus), (Route, Neighbor)); // it is the most already
        Add(EventKind.DemandFalls, 3, (Item, Papyrus), (Route, Stranger));
        PassMonths(3);
        Assert.Equal(40, _city.Commerce.QuotaOf(Find(Neighbor), Papyrus));
        Assert.Equal(15, _city.Commerce.QuotaOf(Find(Stranger), Papyrus));
        Assert.Single(_news); // nobody hears of a city with a closed route
    }

    [Fact]
    public void PricesChange()
    {
        _city.Commerce.SetPrice(Papyrus, (100, 80));
        Add(EventKind.PriceRises, 1, (Item, Papyrus), (Amount, 15));
        Add(EventKind.PriceFalls, 2, (Item, Papyrus), (Amount, 200));
        PassMonths(1);
        Assert.Equal((115, 95), _city.Commerce.PriceOf(Papyrus));
        PassMonths(1);
        Assert.Equal((2, 0), _city.Commerce.PriceOf(Papyrus));
    }

    [Fact]
    public void GiftsAreStored()
    {
        var gift = Add(EventKind.Gift, 1, (Item, Barley), (Amount, 10));
        PassMonths(1);
        Assert.Equal((GiftAnswer.Accept | GiftAnswer.Refuse, "gift_granted_C"), (_news.Single().Answers, _news.Single().Text));
        Assert.True(_events.Answer(gift.Number, GiftAnswer.Accept));
        Assert.Equal(1000, _storage.StockOf(Barley));
        Assert.False(_events.Answer(gift.Number, GiftAnswer.Accept)); // only once
    }

    [Fact]
    public void GiftsWithNoRoomComeAgainAndThenAreLost()
    {
        var anger = Add(EventKind.KingdomFalls, 0, (Amount, 5), (Trigger, (int)EventTrigger.OnlyByEvent));
        Add(EventKind.Gift, 1, (Item, Barley), (Amount, 100), (TooLate, anger.Number)); // the yard takes 32
        PassMonths(1);
        Assert.Equal((GiftAnswer.None, "gift_insufficient_space_C"), (_news.Last().Answers, _news.Last().Text));
        PassMonths(1);
        Assert.Equal("gift_insufficient_space_C", _news.Last().Text);
        PassMonths(1);
        Assert.Equal(["gift_forfeited_C", "rating_change_initial_announcement_D"], _news.Skip(2).Select(each => each.Text));
        Assert.Equal(45, _city.Ratings.Kingdom);
    }

    [Fact]
    public void ChainsWithNoEndDoNotHangTheGame()
    {
        var each   = Add(EventKind.KingdomRises, 1, (Amount, 0));
        var loop   = Add(EventKind.KingdomRises, 0, (Amount, 0), (Trigger, (int)EventTrigger.OnlyByEvent));
        foreach (int number in new[] { each.Number, loop.Number })
            BitConverter.TryWriteBytes(_city.File[136].AsSpan(4 + number * 124 + Completed), (short)loop.Number);
        PassMonths(30);
        Assert.InRange(_city.Events.Count, 2, 150);
        Assert.Equal(EventTrigger.OnlyByEvent, loop.Trigger);
    }

    [Fact]
    public void OldFilesNumberMoneyAndTroopsDifferently()
    {
        var money  = Add(EventKind.Request, 1, (Item, 31));
        var demand = Add(EventKind.DemandRises, 1, (Item, 31));
        EventItems.Renumber(_city.File[136], version: 160);
        Assert.Equal(31, money.Item);
        EventItems.Renumber(_city.File[136], version: 149);
        Assert.Equal((EventItems.Deben, 31), (money.Item, demand.Item));
    }

    [Fact]
    public void PhrasesAreFilledIn()
    {
        var phrases = EventPhrases.Parse("; note\nPHRASE_route_title \t\"Open\"\nPHRASE_route_text  \"[greeting] [name],[reason] go to [city].\"\n");
        Assert.Equal("Open", phrases["route_title"]);
        Assert.Equal("", phrases["other"]);
        Assert.Equal("O Kiya, now go to Nekhen.", EventPhrases.Fill(phrases["route_text"], new Dictionary<string, string>
            { ["greeting"] = "O", ["name"] = "Kiya", ["reason"] = "now", ["city"] = "Nekhen" }));
        Assert.Equal("O Kiya, go to Nekhen.", EventPhrases.Fill(phrases["route_text"], new Dictionary<string, string>
            { ["greeting"] = "O", ["name"] = "Kiya", ["city"] = "Nekhen" }));
    }

    [Fact]
    public void StormsStopTheTradersForAWhile()
    {
        Add(EventKind.SeaTradeProblem, 1);
        Add(EventKind.LandTradeProblem, 2);
        PassMonths(1);
        Assert.Empty(_news); // no route goes by sea
        PassMonths(1);
        Assert.Equal("landslide_title", _news.Single().Title);
        Assert.Equal((0, 48), (_city.TradeDelay(isBySea: true), _city.TradeDelay(isBySea: false)));
    }

    [Fact]
    public void TheWagesOfTheKingdomChangeWithinLimits()
    {
        _city.People[PeopleFact.UsualWages] = 30;
        Add(EventKind.WagesRise, 1, (Amount, 10));
        Add(EventKind.WagesRise, 2, (Amount, 6)); // too much
        Add(EventKind.WagesFall, 3, (Amount, 4));
        PassMonths(2);
        Assert.Equal((40, "wage_change_title_I"), (_city.Workforce.UsualWages, _news.Single().Title));
        PassMonths(1);
        Assert.Equal((36, "wage_change_title_D"), (_city.Workforce.UsualWages, _news.Last().Title));
    }

    [Theory]
    [InlineData(90, 40)]
    [InlineData(80, 40)]
    [InlineData(60, 35)]
    [InlineData(10, 0)]
    public void BadWaterHarmsTheHealthiestTheMost(int before, int after)
    {
        _city.Ratings.Health = before;
        Add(EventKind.BadWater, 1);
        PassMonths(1);
        Assert.Equal((after, "bad_water_title"), (_city.Ratings.Health, _news.Single().Title));
    }

    [Fact]
    public void AMineFallsIfThereIsOne()
    {
        var mine = _city.BuildingStore.New()!.Value;
        mine.Create(BuildingCatalog.GoldMine, 5, 5, 2, _city.Map);
        Add(EventKind.MineCollapse, 1);
        Add(EventKind.MineCollapse, 2);
        PassMonths(2);
        Assert.False(_city.Building(mine.Id).InUse);
        Assert.Equal("goldmine_cavein_title", _news.Single().Title);
    }

    [Fact]
    public void AFloodedPitHasAMessageOfItsOwn()
    {
        var pit = _city.BuildingStore.New()!.Value;
        pit.Create(BuildingCatalog.ClayPit, 5, 5, 2, _city.Map);
        List<int> messages = [];
        _events.AnnouncedAt += (message, _) => messages.Add(message);
        Add(EventKind.ClayPitFlood, 1);
        PassMonths(1);
        Assert.False(_city.Building(pit.Id).InUse);
        Assert.Equal([271], messages);
        Assert.Empty(_news);
    }

    [Fact]
    public void FloodsTurnOutBetterOrWorse()
    {
        _city.Land.SetRiver(River.NextCopy, 50);
        Add(EventKind.FailedFlood, 1);
        Add(EventKind.PerfectFlood, 2);
        PassMonths(1);
        int worse = _city.Land.River(River.NextCopy);
        Assert.InRange(worse, 0, 20);
        PassMonths(1);
        Assert.InRange(_city.Land.River(River.NextCopy), worse + 30, 100);
        Assert.Equal(["flood_fails_title", "perfect_flood_title"], _news.Select(news => news.Title));
    }

    [Fact]
    public void SomeEventsOnlyTell()
    {
        Add(EventKind.Message, 1, (Subtype, (int)MessageKind.BattleLost));
        PassMonths(1);
        Assert.Equal("battle_lost_initial_announcement", _news.Single().Text);
    }
}
