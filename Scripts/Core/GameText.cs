using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>Interface texts, read from Pharaoh_Text.txt by section and index, in the language of the player when there are any.</summary>
public static class GameText
{
	private static Dictionary<int, string[]> _sections;

	static GameText() => Language.Changed += () => _sections = null;

	/// <summary>Reads them all, on any thread, unless there is still no folder to read from.</summary>
	public static void Prepare()
	{
		if (_sections != null || GameFolder.Root == null) return;
		var sections = GameTextFile.ReadSections(GameFolder.ReadText(PharaohFiles.Texts));
		if (Language.Current != Language.English)
			foreach (var (section, lines) in sections)
				for (int i = 0; i < lines.Length; i++) lines[i] = OriginalTexts.Of(Edition.TextPlace(section, i)) ?? lines[i];
		_sections = sections;
	}

	/// <summary>A text of ours, in the language of the player. {0} and so on are the values. What the scenes say goes through here by itself.</summary>
	public static string Own(string text, params object[] values)
	{
		string said = TranslationServer.Translate(text);
		return values.Length == 0 ? said : string.Format(said, values);
	}

	/// <summary>Line of the section, or the fallback text if the file or the line does not exist.</summary>
	public static string Get(int section, int index, string fallback)
	{
		Prepare();
		return _sections != null && _sections.TryGetValue(section, out string[] lines) && index < lines.Length ? lines[index] : OriginalTexts.Of(Edition.TextPlace(section, index)) ?? Own(fallback);
	}
}
