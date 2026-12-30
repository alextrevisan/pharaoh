using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

public class ChiefTests
{
    private const int Sentiment = 0, Migration = 1, Employment = 2, Stocks = 3, Production = 4, Religion = 6, Finances = 7, Crime = 8, Military = 9, Kingdom = 10, Nilometer = 11;

    private readonly SavedCity _city;
    private readonly CityLife _life;

    public ChiefTests()
    {
        var file = SaveFile.Create();
        BitConverter.TryWriteBytes(file[75].AsSpan(44), 60);
        BitConverter.TryWriteBytes(file[37], -100);
        _city = SavedCity.From(file)!;
        _city.Population = 1000;
        _life = new CityLife(_city, new BuildingModels(), seed: 1);
        for (int god = 0; god < 5; god++) _city.Gods.SetDivine(Divine.Mood, god, 50);
    }

    private (int Line, Urgency Urgency, int? Advice, Expert Expert) this[int matter]
    {
        get
        {
            var (text, urgency, advice, expert) = _life.Records.Review.Matters[matter];
            return (((GameTextLine)text.Parts[0]).Line, urgency, advice, expert);
        }
    }

    private object[] Parts(int matter) => _life.Records.Review.Matters[matter].Text.Parts;

    [Theory]
    [InlineData(100, 31, Urgency.None, null, Expert.None)]
    [InlineData(95, 30, Urgency.None, 42, Expert.None)]
    [InlineData(50, 26, Urgency.None, 42, Expert.None)]
    [InlineData(49, 25, Urgency.Serious, 39, Expert.Treasury)]
    [InlineData(29, 23, Urgency.Urgent, 39, Expert.Treasury)]
    [InlineData(0, 20, Urgency.Urgent, 39, Expert.Treasury)]
    public void TheMoodHasAReasonWhenItIsBad(int mood, int line, Urgency urgency, int? advice, Expert expert)
    {
        (_city.People[PeopleFact.Mood], _city.People[PeopleFact.Complaint]) = (mood, (int)Complaint.Taxes);
        Assert.Equal((line, urgency, advice, expert), this[Sentiment]);
        if (mood < 50) Assert.Equal(new GameTextLine(61, 34), Parts(Sentiment)[1]);
    }

    [Fact]
    public void MigrationTellsWhatKeepsPeopleAway()
    {
        Assert.Equal((45, Urgency.Urgent, 69, Expert.Granaries), this[Migration]);
        _city.People.SetHousing(100, 40);
        (_city.People[PeopleFact.Flow], _city.People[PeopleFact.Complaint]) = (50, (int)Complaint.Wages);
        Assert.Equal((46, Urgency.Urgent, 70, Expert.Workers), this[Migration]);
        _city.People[PeopleFact.Flow] = 100;
        Assert.Equal((44, Urgency.None, 66, Expert.None), this[Migration]);
    }

    [Theory]
    [InlineData(100, 100, 84, Urgency.None, 93)]
    [InlineData(100, 85, 77, Urgency.Serious, 86)]
    [InlineData(100, 70, 76, Urgency.Urgent, 85)]
    public void EmploymentMatters(int workforce, int employed, int line, Urgency urgency, int advice)
    {
        _city.Workforce.Set(workforce, workforce, workforce, employed, employed);
        Assert.Equal((line, urgency, advice, Expert.Workers), this[Employment]);
    }

    [Fact]
    public void ACityWithoutFoodIsInTrouble()
    {
        Assert.Equal((95, Urgency.Urgent, 99, Expert.Granaries), this[Stocks]);
        Assert.Equal((18, Urgency.Urgent, 212, Expert.Granaries), this[Production]);
    }

    [Theory]
    [InlineData(new[] { 50, 50, 50, 50, 50 }, 133, Urgency.None, 146)]
    [InlineData(new[] { 80, 80, 80, 80, 80 }, 137, Urgency.None, 150)]
    [InlineData(new[] { 35, 50, 50, 50, 50 }, 133, Urgency.None, 144)]
    [InlineData(new[] { 25, 25, 50, 50, 50 }, 129, Urgency.None, 142)]
    [InlineData(new[] { 25, 10, 50, 50, 50 }, 130, Urgency.Serious, 143)]
    [InlineData(new[] { 10, 10, 10, 10, 10 }, 126, Urgency.Serious, 139)]
    public void AngryGodsAreCounted(int[] moods, int line, Urgency urgency, int advice)
    {
        for (int god = 0; god < moods.Length; god++) _city.Gods.SetDivine(Divine.Mood, god, moods[god]);
        Assert.Equal((line, urgency, advice, Expert.Temples), this[Religion]);
    }

    [Fact]
    public void TheTreasuryIsComparedWithThatOfTheStartOfTheYear()
    {
        _city.Accounts.SetBalance(500);
        _city.Funds = 500;
        Assert.Equal(153, this[Finances].Line);
        _city.Funds = 400;
        Assert.Equal((154, Urgency.Serious, 158, Expert.Treasury), this[Finances]);
        Assert.Equal(100, Parts(Finances)[1]);
        _city.Funds = 700;
        Assert.Equal((152, Urgency.None, 156, Expert.Treasury), this[Finances]);
        _city.Accounts.SetTaxed(100, 0, 101, 0);
        Assert.Equal((151, Urgency.Serious, 155, Expert.Treasury), this[Finances]);
    }

    [Fact]
    public void TheftsAreForgottenEveryMonth()
    {
        Assert.Equal((163, Urgency.None, 169, Expert.Treasury), this[Crime]);
        for (int i = 0; i < 5; i++) _city.CountRobbery(20);
        Assert.Equal((160, Urgency.Serious, 166, Expert.Treasury), this[Crime]);
        Assert.Equal(100, Parts(Crime)[1]);
        while (_life.Advance() is not (TimePassed.Month or TimePassed.Year)) { }
        Assert.Equal((0, 0), (_city.Robberies, _city.Stolen));
    }

    [Fact]
    public void APeacefulCityHasNoRequestsNorThreats()
    {
        Assert.Equal((171, Urgency.None, 178, Expert.Military), this[Military]);
        Assert.Equal((187, Urgency.None, 191, Expert.Political), this[Kingdom]);
    }

    [Theory]
    [InlineData(0, 192, Urgency.Urgent, null)]
    [InlineData(20, 193, Urgency.Serious, 205)]
    [InlineData(100, 197, Urgency.None, 205)]
    public void TheNilometerForetellsTheFlood(int next, int line, Urgency urgency, int? date)
    {
        _city.Land.SetRiver(River.Next, next);
        _city.Land.SetRiver(River.Season, 165); // the second half of June
        Assert.Equal((line, urgency, line + 6, Expert.Granaries), this[Nilometer]);
        Assert.Equal(date, _life.Records.Review.Flood?.Line);
    }
}
