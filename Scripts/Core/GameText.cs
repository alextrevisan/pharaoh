using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>Interface texts, read from Pharaoh_Text.txt by section and index.</summary>
public static class GameText
{
	private static Dictionary<int, string[]> _sections;

	/// <summary>Reads them all, on any thread, unless there is still no folder to read from.</summary>
	public static void Prepare()
	{
		if (GameFolder.Root != null) _sections ??= GameTextFile.ReadSections(GameFolder.ReadText(PharaohFiles.Texts));
	}

	/// <summary>Line of the section, or the fallback text if the file or the line does not exist.</summary>
	public static string Get(int section, int index, string fallback)
	{
		Prepare();
		return _sections != null && _sections.TryGetValue(section, out string[] lines) && index < lines.Length ? lines[index] : fallback;
	}
}
