using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

/// <summary>The files of the translations folder, against the code.</summary>
public class TranslationsTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));
    private static readonly string Folder = Path.Combine(Root, "translations");

    private static string Here([CallerFilePath] string path = "") => path;

    /// <summary>Each text with its translation, which may be empty. The first one is the header.</summary>
    private static Dictionary<string, string> Read(string file)
    {
        var texts = new Dictionary<string, string>();
        foreach (Match entry in Regex.Matches(File.ReadAllText(Path.Combine(Folder, file)).ReplaceLineEndings("\n"), "^msgid ((?:\".*\"\n)+)msgstr ((?:\".*\"(?:\n|$))+)", RegexOptions.Multiline))
            texts.Add(Join(entry.Groups[1].Value), Join(entry.Groups[2].Value));
        return texts;

        static string Join(string lines) => string.Concat(lines.Split('\n').Where(line => line.Length > 1).Select(line => line[1..^1]));
    }

    public static TheoryData<string> Files => [.. Directory.GetFiles(Folder, "*.po").Select(path => Path.GetFileName(path)!)];

    [Fact]
    public void EveryTextOfTheCodeIsInTheTemplate()
    {
        var known   = Read("messages.pot");
        var written = Directory.GetFiles(Path.Combine(Root, "Scripts"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\bOwn\(""((?:[^""\\]|\\.)*)""").Select(match => match.Groups[1].Value)).ToArray();
        Assert.True(written.Length > 50);
        Assert.Empty(written.Where(text => !known.ContainsKey(text))); // translations/update.py puts them there
    }

    [Theory, MemberData(nameof(Files))]
    public void ATranslationHasTheSameTextsAndValues(string file)
    {
        Dictionary<string, string> template = Read("messages.pot"), texts = Read(file);
        Assert.Equal(template.Keys.Order(), texts.Keys.Order());
        Assert.Contains("Language: ", texts[""]);
        Assert.NotEmpty(texts["English"]); // the name of the language
        foreach (var (text, translated) in texts.Where(each => each.Key.Length > 0 && each.Value.Length > 0))
            Assert.True(ValuesOf(text).SequenceEqual(ValuesOf(translated)), text);

        static IEnumerable<string> ValuesOf(string text) => Regex.Matches(text, @"\{\d\}").Select(match => match.Value).Order();
    }
}
