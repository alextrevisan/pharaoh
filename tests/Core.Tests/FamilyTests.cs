using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class FamilyTests
{
    private const int Milestones = 960, CultureGoal = 844, CultureAsked = 868, StartYear = -1000, HelpAt = 956;

    private static readonly BuildingModels Models = BuildingModels.Parse("77,Personal Mansion,{,150,12,2,-2,4,0,0,0,0,0,}\n");

    private readonly SaveFile _file = SaveFile.Create();

    /// <summary>A city in the third mission, with money and nothing else.</summary>
    private (SavedCity City, CityLife Life) Start(int rank = 2, bool hasMansion = false)
    {
        BitConverter.TryWriteBytes(_file[75].AsSpan(0), (short)StartYear);
        BitConverter.TryWriteBytes(_file[75].AsSpan(44), 40);
        BitConverter.TryWriteBytes(_file[75].AsSpan(Scenario.RankAt), (short)rank);
        BitConverter.TryWriteBytes(_file[37], StartYear);
        _file.Mission = 2;
        var city = SavedCity.From(_file)!;
        city.Family.Start(savings: 0);
        (city.Funds, city.Ratings.Kingdom) = (5000, 50);
        city[FamilyFact.KingdomLastYear] = 50;
        if (hasMansion)
        {
            var mansion = city.BuildingStore.New()!.Value;
            mansion.Create(BuildingCatalog.FirstMansion, 10, 10, 3, city.Map);
        }
        return (city, new CityLife(city, Models, seed: 1));
    }

    private static void Days(CityLife life, int days)
    {
        for (int i = 0; i < days * CityClock.StepsPerDay; i++) life.Advance();
    }

    private static void Pass(CityLife life, int months)
    {
        for (int i = 0; i < months * CityClock.DaysPerMonth * CityClock.StepsPerDay; i++) life.Advance();
    }

    [Fact]
    public void TheSalaryStartsWithTheRankAndNeedsAMansion()
    {
        var (city, life) = Start(rank: 5);
        Assert.Equal((5, 20), (city.Family.SalaryRank, city.Family.Salary));
        Pass(life, 2);
        Assert.Equal((0, 5000), (city.Family.Savings, city.Funds));
    }

    [Fact]
    public void AMansionBringsTheSalaryFromTheTreasuryToTheSavings()
    {
        var (city, life) = Start(rank: 5, hasMansion: true);
        Pass(life, 2);
        Assert.Equal((40, 4960, 40), (city.Family.Savings, city.Funds, city.Accounts.ThisYear(Entry.Salary)));
        city.Funds = -6000;
        Pass(life, 1);
        Assert.Equal(40, city.Family.Savings); // the city has too much debt
    }

    [Fact]
    public void GiftsAreWorthLessWhenTheyComeTooOften()
    {
        var (city, _) = Start();
        var family = city.Family;
        Assert.False(family.CanSend(GiftSize.Modest));
        Assert.False(family.Send(GiftSize.Modest));

        family.Savings = 1000;
        Assert.Equal((145, 300, 600), (family.CostOf(GiftSize.Modest), family.CostOf(GiftSize.Generous), family.CostOf(GiftSize.Lavish)));
        Assert.True(family.Send(GiftSize.Lavish));
        Assert.Equal((60, 400, 1), (city.Ratings.Kingdom, family.Savings, family.NameOf(GiftSize.Lavish)));
        family.Savings = 1000;
        Assert.True(family.Send(GiftSize.Lavish));
        Assert.Equal(65, city.Ratings.Kingdom);
        for (int i = 0; i < 4; i++) family.Send(GiftSize.Modest);
        Assert.Equal(65, city.Ratings.Kingdom);
    }

    [Fact]
    public void AYearWithoutGiftsMakesThemWorthAgain()
    {
        var (city, life) = Start();
        city.Family.Savings = 1000;
        city.Family.Send(GiftSize.Modest);
        Pass(life, 11);
        Assert.Equal((11, 1), (city.Family.MonthsSinceGift, city[FamilyFact.RecentGifts]));
        Pass(life, 1);
        Assert.Equal(0, city[FamilyFact.RecentGifts]);
    }

    [Fact]
    public void DonationsAreIncomeAndNoMoreThanTheSavings()
    {
        var (city, _) = Start();
        city.Family.Savings = 300;
        city.Family.Donate(500);
        Assert.Equal((0, 5300, 300, 300), (city.Family.Savings, city.Funds, city.Accounts.Income, city.Accounts.ThisYear(Entry.Donations)));
    }

    [Theory]
    [InlineData(1, 50)] // one less for the year, and one more for asking for less
    [InlineData(2, 49)]
    [InlineData(5, 46)]
    public void TheKingdomLooksAtTheSalary(int salaryRank, int expected)
    {
        var (city, life) = Start();
        city.Family.ChooseSalary(salaryRank);
        Pass(life, 12);
        Assert.Equal(expected, city.Ratings.Kingdom);
    }

    /// <summary>Pharaoh sends money when the city first falls into debt, and only words after that.</summary>
    [Theory]
    [InlineData(2, 2, 3000, 115)]
    [InlineData(2, 0, 6000, 115)]
    [InlineData(2, 4, 2250, 115)]
    [InlineData(10, 2, 3000, 117)]
    public void PharaohHelpsOnce(int rank, int difficulty, int help, int message)
    {
        BitConverter.TryWriteBytes(_file[75].AsSpan(HelpAt), 3000);
        var (city, _) = Start(rank);
        city.ChangeDifficulty(difficulty);
        var life = new CityLife(city, Models, seed: 1);
        var told = new List<int>();
        life.Announced += told.Add;
        (city.Funds, city.Ratings.Prosperity) = (-100, 10);
        Days(life, 2);
        Assert.Equal((help - 100, help), (city.Funds, city.Accounts.ThisYear(Entry.Donations)));
        Assert.Equal(rank == Family.HighestRank ? 10 : 7, city.Ratings.Prosperity);
        Assert.Equal([message], told);

        city.Funds = -100;
        Days(life, 3);
        Assert.Equal((-100, help), (city.Funds, city.Accounts.ThisYear(Entry.Donations)));
        Assert.Equal([message, 116], told);
    }

    /// <summary>Each year in debt costs more than the one before, and it is forgotten once the debt is paid.</summary>
    [Theory]
    [InlineData(0, 2, 5)]
    [InlineData(2, 5, 10)]
    [InlineData(4, 15, 35)]
    public void YearsInDebtHarmTheKingdom(int difficulty, int first, int second)
    {
        const int withoutTribute = 4, againWithoutTribute = 6;
        var (city, _) = Start();
        city.ChangeDifficulty(difficulty);
        var life = new CityLife(city, Models, seed: 1);
        var told = new List<int>();
        life.Announced += told.Add;
        (city.Funds, city.Ratings.Kingdom) = (-100, 100);
        Pass(life, 12);
        Assert.Equal(100 - withoutTribute - first, city.Ratings.Kingdom);
        Assert.Contains(121, told);
        Pass(life, 12);
        Assert.Equal(100 - withoutTribute - first - againWithoutTribute - second, city.Ratings.Kingdom);
        city.Funds = 1000;
        Pass(life, 1);
        Assert.Equal((0, 0), (city[FamilyFact.MonthsInDebt], city[FamilyFact.YearsInDebt]));
    }

    [Theory]
    [InlineData(0, 200)]
    [InlineData(2, 100)]
    [InlineData(4, 75)]
    public void TheDifficultyChangesTheMoney(int difficulty, int expected) => Assert.Equal(expected, SavedCity.MoneyOn(difficulty, 100));

    [Fact]
    public void EachYearWithoutTributeIsWorse()
    {
        var (city, life) = Start();
        city.Funds = 0;
        Pass(life, 12);
        Assert.Equal(46, city.Ratings.Kingdom);
        Assert.Equal([40], life.Records.AdviceOn(Rating.Kingdom));
        Pass(life, 12);
        Assert.Equal(40, city.Ratings.Kingdom);
        Assert.Equal([37], life.Records.AdviceOn(Rating.Kingdom));
        Pass(life, 12);
        Assert.Equal(31, city.Ratings.Kingdom);
        Assert.Equal([34], life.Records.AdviceOn(Rating.Kingdom));
        city.Funds = 1000;
        Pass(life, 12);
        Assert.Equal(30, city.Ratings.Kingdom);
    }

    [Theory]
    [InlineData(0, 54)]
    [InlineData(80, 47)]
    public void TheKingdomExpectsProgressInTime(int cultureGoal, int expected)
    {
        BitConverter.TryWriteBytes(_file[75].AsSpan(Milestones), 1);
        BitConverter.TryWriteBytes(_file[75].AsSpan(CultureGoal), cultureGoal);
        _file[75][CultureAsked] = 1;
        var (city, life) = Start();
        Pass(life, 12);
        Assert.Equal(expected, city.Ratings.Kingdom);
    }

    [Fact]
    public void ThereIsOneMansionOfTheSizeOfTheRank()
    {
        BitConverter.TryWriteBytes(_file[75].AsSpan(1032 + 26 * 2), (short)1);
        var (city, life) = Start(rank: 7, hasMansion: true);
        Assert.Equal([false, true, false], new[] { 77, 78, 79 }.Select(life.Site.Allows));
        Assert.True(life.Site.HasBuilding(78)); // any of them counts
    }
}
