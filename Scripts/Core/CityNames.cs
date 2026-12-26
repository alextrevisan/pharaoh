namespace pharaoh.Scripts.Core;

/// <summary>The names of the cities, Egyptian or classical as the player likes.</summary>
public static class CityNames
{
	private const int Egyptian = 195, Classical = 21; // text sections

	public static string Of(int number) =>
		GameText.Get(SettingsManager.Instance.UsesClassicalNames ? Classical : Egyptian, number, string.Empty);
}
