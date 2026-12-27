using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

public enum ImportResult { Done, NotFound, SameLanguage }

/// <summary>
/// The texts of the original in the language of the player. They come from a copy of the game in that language, kept in a .po file
/// that people can also edit, and what that copy does not have comes from our translations. See Edition for the names of the places.
/// </summary>
public static class OriginalTexts
{
	private const string Folder = "user://languages", ShippedFolder = "res://translations/original";

	private static Dictionary<string, string> _edition = [];
	private static Translation _shipped, _ofScenes;

	/// <summary>Whether there are texts from a copy of the game in this language.</summary>
	public static bool IsImported => _edition.Count > 0;

	/// <summary>The text of that place, or null if it is only in English.</summary>
	public static string Of(string place) =>
		_edition.TryGetValue(place, out string text) ? text : _shipped?.GetMessage(place).ToString() is { Length: > 0 } ours ? ours : null;

	/// <summary>Gets the texts of the language. The scenes have some of them in English, and they change by themselves.</summary>
	internal static void Load(string language, Translation own)
	{
		if (_ofScenes != null) TranslationServer.RemoveTranslation(_ofScenes);
		(_edition, _shipped, _ofScenes) = ([], null, null);
		if (own == null) return;

		string shipped = $"{ShippedFolder}/{language}.po";
		if (ResourceLoader.Exists(shipped)) _shipped = GD.Load<Translation>(shipped);
		var texts = Read(language);
		_edition  = texts.Where(text => text.Translated.Length > 0).GroupBy(text => text.Place).ToDictionary(same => same.Key, same => same.First().Translated);
		_ofScenes = new Translation { Locale = language };
		foreach (var same in texts.Where(text => text.Place.StartsWith("text/")).GroupBy(text => text.English))
			if (own.GetMessage(same.Key).IsEmpty && same.Select(text => Of(text.Place)).FirstOrDefault(text => text != null) is { } translated)
				_ofScenes.AddMessage(same.Key, translated);
		TranslationServer.AddTranslation(_ofScenes);
	}

	/// <summary>Copies the texts from a game in the current language: its folder, its CD or the image of one. What was already there and it lacks stays.</summary>
	public static ImportResult Import(string path)
	{
		try
		{
			if (GameFolder.Root is not { } root || Edition.Open(path) is not { } edition || Edition.Open(root) is not { } english) return ImportResult.NotFound;
			if (edition.IsSameLanguageAs(english)) return ImportResult.SameLanguage;
			string language = Language.Current;
			var texts = english.With(edition, Read(language).GroupBy(text => text.Place).ToDictionary(same => same.Key, same => same.First().Translated)).ToArray();
			Directory.CreateDirectory(ProjectSettings.GlobalizePath(Folder));
			using (var file = new StreamWriter(PathOf(language))) TranslationFile.Write(file, language, texts);
			Language.Use(language);
			return ImportResult.Done;
		}
		catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
		{
			GD.PushWarning($"The texts could not be imported: {error.Message}");
			return ImportResult.NotFound;
		}
	}

	private static string PathOf(string language) => ProjectSettings.GlobalizePath($"{Folder}/{language}.po");

	private static TranslatedText[] Read(string language) =>
		File.Exists(PathOf(language)) ? TranslationFile.Read(File.ReadAllText(PathOf(language))).ToArray() : [];
}
