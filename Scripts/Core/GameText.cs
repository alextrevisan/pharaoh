using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>Interface texts, read from Pharaoh_Text.txt by section and index.</summary>
public static class GameText
{
	private static readonly Dictionary<int, string[]> Sections = new();

	/// <summary>Line of the section, or the fallback text if the file or the line does not exist.</summary>
	public static string Get(int section, int index, string fallback)
	{
		if (!Sections.TryGetValue(section, out string[] lines))
			Sections[section] = lines = GameTextFile.ReadSection(GameFolder.ReadText(PharaohFiles.Texts), section);
		return index < lines.Length ? lines[index] : fallback;
	}
}
