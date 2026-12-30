using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace Pharaoh.Core.Tests;

/// <summary>The folders of the core are layers, and each one only knows those before it.</summary>
public class LayersTests
{
    private static readonly string[] Layers = ["GameData", "State", "Placement", "Simulation"];

    private static readonly string Core = FolderOfCore();
    private static string FolderOfCore([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "core"));

    // Text is matched too, so that what looks like a comment in it stays.
    private static readonly Regex TextOrComment = new(@"""(\\.|[^""\\\n])*""|//.*|/\*[\s\S]*?\*/");
    private static string CodeOf(string file) => TextOrComment.Replace(File.ReadAllText(file), match => match.Value[0] == '"' ? match.Value : " ");

    /// <summary>The name of a layer in a using or before one of its types. A member may have the same name.</summary>
    private static Regex NameOf(string layer) => new($@"\busing\b.*\b{layer}\b|\bCore\.{layer}\b|(?<![\w.]){layer}\.(?=[A-Z])");

    private static IEnumerable<string> FilesOf(string layer) => Directory.EnumerateFiles(Path.Combine(Core, layer), "*.cs", SearchOption.AllDirectories).Order();

    [Theory, InlineData("GameData"), InlineData("State"), InlineData("Placement")]
    public void EachLayerOnlyKnowsThoseBelow(string layer)
    {
        var above = Layers.SkipWhile(each => each != layer).Skip(1).Select(NameOf).ToArray();
        var found = from file in FilesOf(layer)
            from line in CodeOf(file).Split('\n')
            where above.Any(name => name.IsMatch(line))
            select $"{Path.GetFileName(file)}: {line.Trim()}";
        Assert.True(!found.Any(), string.Join("\n", found));
    }

    /// <summary>In the namespace of another layer, or with a using for all the files, one would see its types without naming it.</summary>
    [Fact]
    public void NoFileSeesAnotherLayerWithoutNamingIt()
    {
        foreach (string layer in Layers)
            Assert.All(FilesOf(layer), file => Assert.Matches($@"(?m)^namespace Pharaoh\.Core\.{layer}\b", CodeOf(file)));
        Assert.DoesNotContain(Directory.EnumerateFiles(Core, "*.cs", SearchOption.AllDirectories), file => File.ReadAllText(file).Contains("global using Pharaoh"));
        Assert.DoesNotContain("<Using", File.ReadAllText(Path.Combine(Core, "core.csproj")));
    }
}
