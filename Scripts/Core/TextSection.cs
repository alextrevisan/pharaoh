namespace pharaoh.Scripts.Core;

/// <summary>A section of the game texts. It keeps only the number, as the language can change while the game runs.</summary>
public readonly record struct TextSection(int Number)
{
	/// <summary>Line of the section without the spaces around it, or empty if it does not exist.</summary>
	public string this[int line] => GameText.Get(Number, line, string.Empty).Trim();
}
