using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Xunit;

public class HelpTopicsTests
{
    [Theory]
    [InlineData(BuildingCatalog.Granary, 3)]
    [InlineData(BuildingCatalog.FirstTemple, 67)]
    [InlineData(BuildingCatalog.GreatLibrary, 481)]
    [InlineData(9999, HelpTopics.Contents)]
    public void BuildingsHaveTheirTopic(int type, int topic) => Assert.Equal(topic, HelpTopics.OfBuilding(type));

    [Theory]
    [InlineData(2, 54)]
    [InlineData(4, 55)]
    [InlineData(9, 375)]
    [InlineData(15, 38)]
    [InlineData(18, 371)]
    public void MonumentsGoByTheirKind(int number, int topic) => Assert.Equal(topic, HelpTopics.OfMonument(number));

    [Fact]
    public void TheLastOverseerIsOfMonuments() => Assert.Equal((20, 373), (HelpTopics.OfOverseer(0), HelpTopics.OfOverseer(12)));

    [Theory]
    [InlineData(113, 1)]
    [InlineData(130, 2)]
    [InlineData(301, 6)]
    [InlineData(111, null)]
    public void SomeMessagesLeadToAnOverseer(int message, int? overseer) => Assert.Equal(overseer, HelpTopics.OverseerOf(message));
}
