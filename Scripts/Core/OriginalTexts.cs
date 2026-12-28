using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>
/// The texts of the original in the language of the player. They come from a .po file of the player, beside the saved games, and
/// what it does not have comes from our translations. See TextPlace for the names of the places.
/// </summary>
public static class OriginalTexts
{
	private const string Folder = "user://languages", ShippedFolder = "res://translations/original";

	private static Dictionary<string, string> _ofPlayer = [];
	private static Translation _shipped, _ofScenes;

	/// <summary>The text of that place, or null if it is only in English.</summary>
	public static string Of(string place) =>
		_ofPlayer.TryGetValue(place, out string text) ? text : _shipped?.GetMessage(place).ToString() is { Length: > 0 } ours ? ours : null;

	/// <summary>Gets the texts of the language. The scenes have some of them in English, and they change by themselves.</summary>
	internal static void Load(string language, Translation own)
	{
		if (_ofScenes != null) TranslationServer.RemoveTranslation(_ofScenes);
		(_ofPlayer, _shipped, _ofScenes) = ([], null, null);
		if (own == null) return;

		string shipped = $"{ShippedFolder}/{language}.po";
		if (ResourceLoader.Exists(shipped)) _shipped = GD.Load<Translation>(shipped);
		var texts = Read(language);
		_ofPlayer = texts.Where(text => text.Translated.Length > 0).GroupBy(text => text.Place).ToDictionary(same => same.Key, same => same.First().Translated);
		_ofScenes = new Translation { Locale = language };
		foreach (var same in texts.Where(text => text.Place.StartsWith("text/")).GroupBy(text => text.English))
			if (own.GetMessage(same.Key).IsEmpty && same.Select(text => Of(text.Place)).FirstOrDefault(text => text != null) is { } translated)
				_ofScenes.AddMessage(same.Key, translated);
		TranslationServer.AddTranslation(_ofScenes);
	}

	private static TranslatedText[] Read(string language)
	{
		string path = ProjectSettings.GlobalizePath($"{Folder}/{language}.po");
		return File.Exists(path) ? TranslationFile.Read(File.ReadAllText(path)).ToArray() : [];
	}
}
