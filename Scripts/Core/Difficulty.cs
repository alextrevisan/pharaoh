namespace pharaoh.Scripts.Core;

/// <summary>Difficulty level chosen by the player.</summary>
public static class Difficulty
{
	public const int Normal = 2;

	private const int TextSection = 153;

	private static readonly string[] Names = ["Very easy", "Easy", "Normal", "Hard", "Very hard"];

	public static int Highest => Names.Length - 1;

	/// <summary>Name of the level, or empty if it does not exist.</summary>
	public static string Name(int level) =>
		level >= 0 && level < Names.Length ? GameText.Get(TextSection, level + 1, Names[level]) : string.Empty;
}
