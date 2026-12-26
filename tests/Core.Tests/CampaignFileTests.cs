using Pharaoh.Core.GameData;
using Xunit;

public class CampaignFileTests
{
    // Two towns to pick after the first one, a mission shared by both paths, and a campaign that starts by asking.
    private static readonly CampaignFile File = CampaignFile.Parse("""
        ; a comment
        [MISSION_NAMES]
        One
        Two
        Three
        [FIRST]
        mission=0,200,0,0
        choicescreen= 3,19
        choice= 1,436,328,20
        choice= 2,363,245,21
        mission=1,201,1,1
        mission=2,202,2,2
        mission=3,203,3,9,1,2
        [SECOND]
        choicescreen= 1,22
        choice= 3,297,355,23
        choice= 4,457,287,24
        mission=4,204,4,3
        mission=5,205,5,4
        """.ReplaceLineEndings("\r\n"));

    private static int? After(int mission, int choice = 0) =>
        File.Find(mission) is var (section, step) ? section.After(step, choice)?.Mission : null;

    [Fact]
    public void ReadsNamesAndChoices()
    {
        Assert.Equal(["One", "Two", "Three"], File.Names);
        Assert.Equal(["FIRST", "SECOND"], File.Sections.Select(section => section.Key));
        var step = File.Sections[0].Steps[0];
        Assert.Equal((3, 19), (step.Picture, step.Title));
        Assert.Equal([new CampaignChoice(1, 436, 328, 20), new CampaignChoice(2, 363, 245, 21)], step.Choices);
    }

    [Fact]
    public void TheChoicePicksThePath()
    {
        Assert.Equal(1, After(0, 0));
        Assert.Equal(2, After(0, 1));
    }

    [Fact]
    public void PathsMeetAgainAndTheCampaignEnds()
    {
        Assert.Equal(3, After(1));
        Assert.Equal(3, After(2));
        Assert.Null(After(3));
    }

    /// <summary>It goes on from the furthest one, even if an earlier one is played again.</summary>
    [Theory]
    [InlineData(new int[0], null)]
    [InlineData(new[] { 0 }, 0)]
    [InlineData(new[] { 0, 2 }, 2)]
    [InlineData(new[] { 0, 1, 2, 3 }, null)] // it is over
    public void TheFamilyGoesOnFromTheLastMissionThatItWon(int[] won, int? from) =>
        Assert.Equal(from, File.Sections[0].LastWon(won.Contains)?.Mission);

    [Fact]
    public void ACampaignMayStartByAsking()
    {
        var second = File.Sections[1];
        Assert.Null(second.Steps[0].Mission);
        Assert.Equal(5, second.After(second.Steps[0], 1)?.Mission);
        Assert.Null(After(4));
    }

    [Theory]
    [InlineData(-1, new[] { 0 })]
    [InlineData(0, new[] { 0, 1, 2 })]
    [InlineData(2, new[] { 0, 2, 3 })]
    [InlineData(3, new[] { 0, 3, 4, 5 })]
    public void AMissionIsReachedByWinningOneThatLeadsToIt(int won, int[] reached) =>
        Assert.Equal(reached, Enumerable.Range(0, 7).Where(mission => File.IsReached(mission, other => other == won)));
}
