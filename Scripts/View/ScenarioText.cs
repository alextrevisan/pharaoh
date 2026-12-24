using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Texts and picture that describe a scenario, in the words of the original game.</summary>
public static class ScenarioText
{
	private const int Terms             = 44;
	private const int MissionDifficulty = 32;
	private const int Housing           = 29;
	private const int HousingPlural     = 20;

	private const int FirstExpansionPicture = 19;

	public static string Year(int year) =>
		$"{Mathf.Abs(year)} {(year < 0 ? GameText.Get(20, 0, "BC") : GameText.Get(20, 1, "AD"))}";

	public static string Climate(Scenario s)  => GameText.Get(Terms, 77 + s.Climate, string.Empty);
	public static string Military(Scenario s) => GameText.Get(Terms, 112 + s.MilitaryActivity, string.Empty);
	public static string Difficulty(Scenario s) => GameText.Get(MissionDifficulty, 22 + s.Difficulty, string.Empty);

	public static string Land(Scenario s) => GameText.Get(Terms, s.MapSize switch
	{
		56  => 121,
		84  => 122,
		112 => 123,
		140 => 124,
		170 => 125,
		_   => 126,
	}, string.Empty);

	/// <summary>E.g. "5 Palatial Estates". Empty if housing is not a goal.</summary>
	public static string HousingGoal(Scenario s) => s.HousingCount == 0 ? string.Empty
		: $"{s.HousingCount}  {GameText.Get(Housing, s.HousingLevel + (s.HousingCount > 1 ? HousingPlural : 0), "houses")}";

	/// <summary>Name of the monument, or empty for 0, which means none.</summary>
	public static string Monument(int id) => id == 0 ? string.Empty : GameText.Get(198, id, string.Empty);

	/// <summary>Picture of the scenario, or null if there is none.</summary>
	public static Texture2D Picture(Scenario s)
	{
		string path = s.Picture < FirstExpansionPicture
			? $"vfs://Pharaoh_Unloaded.sg3/{634 + s.Picture}.png"
			: $"vfs://Expansion.sg3/{864 + s.Picture - FirstExpansionPicture}.png";
		return s.Picture >= 0 && ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
	}
}
