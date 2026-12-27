using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The saved games that the player does not name. They are written behind the scenes, so the city does not stop.</summary>
public static class CitySaves
{
	private const int Kept = 5; // of the automatic ones
	private static readonly object OneAtATime = new();

	public static string QuickPath => SaveManager.SavePath(FamilyHome.FamilyName, "quicksave");

	/// <summary>In the same file each time, with the names of the original: one for the campaign and another for the other maps.</summary>
	public static void Autosave(SavedCity city)
	{
		var settings = SettingsManager.Instance;
		if (settings.Autosaves) Write(city, SaveManager.SavePath(FamilyHome.FamilyName, city.File.Mission >= 0 ? "autosave_history" : "autosave"), settings.KeepsAutosaves ? Kept : 1);
	}

	/// <summary>When a year starts, apart from the others, so that there is always one from long ago.</summary>
	public static void SaveYear(SavedCity city)
	{
		if (SettingsManager.Instance.KeepsYears) Write(city, SaveManager.SavePath(FamilyHome.FamilyName, city.File.Mission >= 0 ? "yearly_history" : "yearly"), Kept);
	}

	/// <summary>False if it could not be written.</summary>
	public static Task<bool> QuickSave(SavedCity city) => Write(city, QuickPath, 1);

	private static Task<bool> Write(SavedCity city, string path, int kept)
	{
		var file = city.Snapshot();
		return Errands.Run(() =>
		{
			try
			{
				lock (OneAtATime)
				{
					SaveRotation.MakeRoom(path, kept);
					SavedCity.Write(file, path);
				}
				return true;
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				GD.PushWarning($"The city could not be saved: {e.Message}");
				return false;
			}
		});
	}
}
