using System.Globalization;

namespace pharaoh.Scripts.Core;

/// <summary>Numbers that may be large, such as money and people, the way that the player wants to read them.</summary>
public static class Numbers
{
	/// <summary>31665, or 31,665 with <see cref="SettingsManager.SeparatesThousands"/>.</summary>
	public static string Of(int number) => number.ToString(SettingsManager.Instance.SeparatesThousands ? "N0" : "D", CultureInfo.InvariantCulture);
}
