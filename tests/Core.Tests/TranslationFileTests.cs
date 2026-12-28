using Pharaoh.Core.GameData;
using Xunit;

namespace Core.Tests;

public class TranslationFileTests
{
    [Fact]
    public void EachText_HasItsPlace()
    {
        Assert.Equal([new("text/1/0", "A \"b\" \\ c", "Á\n\"b\""), new("text/1/1", "Bread", "")],
            TranslationFile.Read("msgid \"\"\nmsgstr \"\"\n\"Language: pt_BR\\n\"\n\nmsgctxt \"text/1/0\"\nmsgid \"A \\\"b\\\" \\\\ c\"\nmsgstr \"Á\\n\\\"b\\\"\"\n\nmsgctxt \"text/1/1\"\nmsgid \"Bread\"\nmsgstr \"\"\n"));
        // Editors break the long lines, and add notes.
        Assert.Equal([new("text/2/0", "One two", "Um dois")],
            TranslationFile.Read("# note\nmsgctxt \"text/2/0\"\nmsgid \"\"\n\"One \"\n\"two\"\nmsgstr \"\"\n\"Um \"\n\"dois\"\n"));
    }

    [Fact]
    public void ThePlaces_AreThoseOfTheTranslations() =>
        Assert.Equal(["text/19/217", "message/439/title", "event/route_title", "mission/0"],
            [TextPlace.OfLine(19, 217), TextPlace.OfMessage(439, 0), TextPlace.OfEvent("route_title"), TextPlace.OfMission(0)]);

    [Fact]
    public void ThePhrasesOfTheEvents_KeepTheirNumbersInAnotherLanguage()
    {
        var phrases = EventPhrases.Parse("PHRASE_a \"One\"\nPHRASE_b \"Two\"\n");
        var others  = phrases.In(name => name == "b" ? "Dois" : null);
        Assert.Equal(("One", "Dois", 1), (others["a"], others["b"], others.NumberOf("b")));
    }
}
