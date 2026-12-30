using System.Runtime.CompilerServices;
using Xunit;

/// <summary>
/// The scenes go on as in Scenes.expected. When something is meant to change, UPDATE_SCENES=1 writes that file again:
/// UPDATE_SCENES=1 dotnet test tests/Core.Tests --filter ScenesTests
/// </summary>
public class ScenesTests
{
    public static TheoryData<string> All => new(Scenes.Names);

    [Theory, MemberData(nameof(All))]
    public void TheCityGoesOnAsBefore(string scene)
    {
        string expected = Expected(scene), actual = Scenes.Run(scene);
        var (before, now) = (Moments(expected), Moments(actual));
        var different = before.Keys.Union(now.Keys).Where(moment => before.GetValueOrDefault(moment) != now.GetValueOrDefault(moment)).ToArray();
        Assert.True(different.Length == 0, $"{scene} is different at {string.Join(", ", different)}\n{string.Join('\n', different.Select(moment =>
            $"{moment}: expected {before.GetValueOrDefault(moment) ?? "nothing"}, got {now.GetValueOrDefault(moment) ?? "nothing"}"))}");
        Assert.Equal(expected, actual);
    }

    /// <summary>Without this the scenes would prove nothing.</summary>
    [Fact]
    public void SomeoneWorksOnEachMonument()
    {
        Assert.All(Scenes.OfMonuments, name =>
        {
            var scene = Scenes.Of(name);
            Assert.True(scene.Progress["month12"] > scene.Alone["month12"], $"{name} stays at {scene.Alone["month12"]}% without a god");
            Assert.True(scene.Progress["month3"] < 100, $"{name} is done before it is saved");
            if (scene.Workers.Count > 0)
            {
                Assert.True(scene.Progress["reloaded"] > scene.Progress["month3"], $"{name} stays at {scene.Progress["month3"]}% after it is loaded");
                Assert.True(scene.Progress["reloaded"] > scene.Alone["reloaded"], $"{name} stays at {scene.Alone["reloaded"]}% without a god after it is loaded");
            }
            Assert.True(scene.Workers.All(scene.Seen.Contains), $"{name} never had figures of types {string.Join(", ", scene.Workers.Except(scene.Seen))}");
        });
    }

    private static Dictionary<string, string> Moments(string digests) =>
        digests.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ', 2)).ToDictionary(parts => parts[0], parts => parts[1]);

    // Each line of the file begins with the name of its scene.
    private static string Expected(string scene) =>
        string.Concat(Before.Value.Where(line => line.StartsWith(scene + " ", StringComparison.Ordinal)).Select(line => line[(scene.Length + 1)..] + "\n"));

    private static readonly Lazy<string[]> Before = new(() =>
    {
        if (Environment.GetEnvironmentVariable("UPDATE_SCENES") == "1")
        {
            File.WriteAllText(ExpectedPath(), string.Concat(from scene in Scenes.Names
                from line in Scenes.Run(scene).Split('\n', StringSplitOptions.RemoveEmptyEntries) select $"{scene} {line}\n"));
            throw new InvalidOperationException("Scenes.expected was written again and nothing was compared. Run the tests without UPDATE_SCENES.");
        }
        return File.ReadAllLines(ExpectedPath());
    });

    private static string ExpectedPath([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "Scenes.expected");
}
