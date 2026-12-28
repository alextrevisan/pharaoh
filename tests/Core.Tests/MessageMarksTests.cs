using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

public class MessageMarksTests
{
    [Theory]
    [InlineData("@PA new city.  @PIt grows.", "        A new city.\n        It grows.")]
    [InlineData("@PA new city.  @L@PIt grows.", "        A new city.\n\n        It grows.")]
    [InlineData("Taxes @L@L@L@PThey pay. @L", "Taxes\n\n        They pay.")]
    [InlineData("One @4city and @G56", "One @4city and @G56")]
    public void MarksBecomeLines(string marked, string text) => Assert.Equal(text, MessageMarks.ToLines(marked));
}
