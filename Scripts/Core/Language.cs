using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>The language of the interface. Each file of the translations folder is one: see the README there.</summary>
public static class Language
{
	public const string English = "en";

	private const string Folder = "res://translations";

	/// <summary>Every translation tells here how its language calls itself.</summary>
	private const string OwnName = "English";

	private static Dictionary<string, Translation> _translations;

	/// <summary>Another language was chosen. Whatever keeps texts reads them again.</summary>
	public static event Action Changed;

	private static Dictionary<string, Translation> Translations => _translations ??= ResourceLoader.ListDirectory(Folder)
		.Where(file => file.EndsWith(".po")).Order().Select(file => GD.Load<Translation>($"{Folder}/{file}")).ToDictionary(each => each.Locale);

	/// <summary>The code and the name of each one, with English first.</summary>
	public static IReadOnlyList<(string Code, string Name)> All =>
		[(English, OwnName), .. Translations.Select(each => (each.Key, each.Value.GetMessage(OwnName).ToString()))];

	public static string Current { get; private set; } = English;

	/// <summary>Changes all the texts. A language that does not exist is English.</summary>
	public static void Use(string code)
	{
		foreach (var each in Translations.Values) TranslationServer.RemoveTranslation(each);
		bool exists = Translations.TryGetValue(code ?? English, out var chosen);
		if (exists) TranslationServer.AddTranslation(chosen);
		Current = exists ? code : English;
		OriginalTexts.Load(Current, chosen);
		TranslationServer.SetLocale(English); // the texts may be new while the language is the same, and without a change the scenes would not know
		TranslationServer.SetLocale(Current);
		Changed?.Invoke();
	}
}
