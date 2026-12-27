using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class MessagesTests
{
    private const int CityRecord = 106, Nekhen = 9;

    private static readonly EventPhrases Phrases = EventPhrases.Parse("""
        PHRASE_general_request_title_P "One"
        PHRASE_general_request_comply_reason_P_A "Two"
        PHRASE_general_request_comply_reason_P_B "Three"
        PHRASE_general_request_comply_reason_P_C "Four"
        PHRASE_general_request_title_C "Five"
        PHRASE_mastaba_congratulations "Six"
        PHRASE_rating_change_reason_I_B "Seven"
        PHRASE_rating_change_title_I "Eight"
        """);

    private readonly SavedCity _city;

    public MessagesTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75], (short)-100);
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 40);
        BitConverter.TryWriteBytes(file[37], -100);
        (file[50][2 * CityRecord], file[50][2 * CityRecord + 3]) = (1, Nekhen);
        _city = SavedCity.From(file)!;
        for (int y = 16; y < 25; y++)
            for (int x = 16; x < 25; x++) _city.Map.SetCell(x, y, new CityCell(1, 0, default, 0)); // land, not out of the map
    }

    [Fact]
    public void PhrasesHaveTheNumbersOfTheOriginal()
    {
        string[] order = ["general_request_title_P", "general_request_comply_reason_P_A", "general_request_title_C", "rating_change_title_I",
            "general_request_comply_reason_P_B", "general_request_comply_reason_P_C", "rating_change_reason_I_B", "mastaba_congratulations"];
        Assert.Equal(order, Enumerable.Range(0, order.Length).Select(Phrases.NameOf));
        Assert.Equal(Enumerable.Range(0, order.Length), order.Select(Phrases.NumberOf));
        Assert.Equal((-1, ""), (Phrases.NumberOf("none"), Phrases.NameOf(-1)));
    }

    [Fact]
    public void LastMessageComesFirstAndStaysInTheFile()
    {
        _city.Messages.Add(249);
        _city.Messages.Add(111, 76);
        var all = SavedCity.From(_city.File)!.Messages.All;
        Assert.Equal([(111, 76, -100, false), (249, 0, -100, false)], all.Select(each => (each.Number, each.Building, each.Year, each.IsRead)));
        Assert.Equal((2, 2), (BitConverter.ToInt32(_city.File[78]), BitConverter.ToInt32(_city.File[79])));
        Assert.All(all, each => Assert.False(each.HasPhrases));
    }

    [Fact]
    public void DeletingLeavesTheLessonsAndTheUnread()
    {
        foreach (int number in new[] { 249, 111, 112, 326 }) _city.Messages.Add(number);
        foreach (var each in _city.Messages.All.Where(each => each.Number != 112))
        {
            var message = each;
            message.IsRead = true;
        }
        _city.Messages.DeleteRead(each => each.Number == 249);
        Assert.Equal([112, 249], _city.Messages.All.Select(each => each.Number));
        Assert.True(_city.Messages.HasUnread);

        _city.Messages.Delete(_city.Messages.All[0]);
        Assert.False(_city.Messages.HasUnread);
        _city.Messages.Add(113); // takes the place of one that is gone, but comes first
        Assert.Equal([113, 249], _city.Messages.All.Select(each => each.Number));
    }

    [Fact]
    public void OldMessagesGoAwayAfterSomeYearsExceptTheLessons()
    {
        _city.Messages.Add(249);
        _city.Messages.Add(111);
        BitConverter.TryWriteBytes(_city.File[37], _city.CurrentYear + 4);
        _city.Messages.Add(112);
        _city.Messages.DeleteOld(5, each => each.Number == 249);
        Assert.Equal([112, 111, 249], _city.Messages.All.Select(each => each.Number));
        BitConverter.TryWriteBytes(_city.File[37], _city.CurrentYear + 1);
        _city.Messages.DeleteOld(5, each => each.Number == 249);
        Assert.Equal([112, 249], _city.Messages.All.Select(each => each.Number));
    }

    [Fact]
    public void NewsOfEventsCanBeReadAgain()
    {
        var news = new EventNews("general_request_title_P", "general_request_title_C", "general_request_comply_reason_P_B",
            new EventFacts(13, 8, 6, Nekhen), new EventFacts(4, 2, 6, -1), 5, GiftAnswer.None);
        _city.Messages.Add(news, Phrases);
        var message = Assert.Single(_city.Messages.All);
        Assert.Equal((MessageLog.Request, true), (message.Number, message.HasPhrases));
        Assert.Equal(news with { Event = 0 }, _city.Messages.NewsOf(message, Phrases));
    }

    [Theory]
    [InlineData("gift_title_P", GiftAnswer.None, MessageLog.Gift)]
    [InlineData("gift_title_C", GiftAnswer.Accept, MessageLog.Gift)]
    [InlineData("foreign_army_attacks_you_title", GiftAnswer.None, MessageLog.Attack)]
    [InlineData("rating_change_title_I", GiftAnswer.None, MessageLog.General)]
    [InlineData("distant_battle_title_P", GiftAnswer.None, 272)]
    [InlineData("price_change_title_D", GiftAnswer.None, 278)]
    [InlineData("general_request_title_C", GiftAnswer.None, MessageLog.Request)]
    public void NewsHaveTheTemplateOfTheirKind(string title, GiftAnswer answers, int number) =>
        Assert.Equal(number, _city.Messages.Add(new EventNews(title, "", "", default, default, 0, answers), Phrases)!.Value.Number);

    [Fact]
    public void FullListTakesNoMore()
    {
        for (int i = 0; i < 1000; i++) Assert.NotNull(_city.Messages.Add(111));
        Assert.Null(_city.Messages.Add(112));
    }

    [Fact]
    public void MessagesTellWhereItHappened()
    {
        var fire = _city.Messages.Add(111, 76, (20, 22))!.Value;
        var none = _city.Messages.Add(111, 76)!.Value;
        Assert.Equal(_city.Map.GridCell(20, 22), BitConverter.ToInt32(_city.File[77], 4));
        Assert.Equal((20, 22), _city.Messages.PlaceOf(fire));
        Assert.Null(_city.Messages.PlaceOf(none));
    }

    [Fact]
    public void AnArmyIsFoundWhereItIsNow()
    {
        var company = _city.NewCompany(Company.FirstEnemy)!.Value;
        company.Attack(Fighters.EgyptianInfantryman, (18, 19), 0, 0, 2, 1, 0);
        var news    = new EventNews("foreign_army_attacks_you_title", "", "", default, default, 2, GiftAnswer.None, company.Invasion, company.Post);
        var message = _city.Messages.Add(news, Phrases)!.Value;
        Assert.Equal((MessageLog.Landing, (18, 19)), (message.Number, _city.Messages.PlaceOf(message)!.Value));

        company.Post = (23, 24);
        Assert.Equal((23, 24), _city.Messages.PlaceOf(message));
        company.Delete();
        Assert.Equal((18, 19), _city.Messages.PlaceOf(message));
    }

    [Fact]
    public void SpotsAreThoseOfTheTroublesSinceTheLastYear()
    {
        _city.Messages.Add(111, 76, (20, 22));
        _city.Messages.Add(130, 0, (16, 16));
        _city.Messages.Add(112, 76);
        _city.Messages.Add(112, 76, (17, 20));
        Assert.Equal([(20, 22), (17, 20)], Spots());

        BitConverter.TryWriteBytes(_city.File[77].AsSpan(8), (short)(_city.CurrentYear - 2));
        Assert.Equal([(17, 20)], Spots());

        IReadOnlyList<(int, int)> Spots() => _city.Messages.Spots(message => message.Number is 111 or 112);
    }
}
