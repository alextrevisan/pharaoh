using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.Core;

public abstract record StartRequest;
public record LoadSave(string Path)       : StartRequest;
/// <summary>The savings are what the family has from the mission before.</summary>
public record StartMission(int MissionId, int Savings = 0) : StartRequest;
public record StartMap(string Path)       : StartRequest;

/// <summary>Single point through which the menus start a game.</summary>
public static class GameLauncher
{
	private const int Carryover = 307; // the section of texts that tells what each mission keeps from the one before

	private static bool KeepsSavings(int mission) => GameText.Get(Carryover, mission, "0").StartsWith('1');

	public static void Start(Node from, StartRequest request)
	{
		string campaign = GameFolder.Resolve(PharaohFiles.Scenarios) ?? string.Empty;
		var game = request switch
		{
			LoadSave save        => SavedCity.Load(save.Path),
			StartMission mission => SavedCity.StartMission(campaign, mission.MissionId, SettingsManager.Instance.Difficulty, KeepsSavings(mission.MissionId) ? mission.Savings : 0),
			StartMap file        => SavedCity.StartMap(file.Path, campaign, SettingsManager.Instance.Difficulty),
			_                    => null,
		};
		if (game == null)
		{
			ConfirmDialog.ShowNotice(from, "Map not available", request is LoadSave ? "This saved game could not be read." : "The map of this mission could not be read.");
			return;
		}

		if (request is LoadSave) SettingsManager.Instance.Difficulty = game.Difficulty; // the level goes with the saved game
		City.City.Game    = game;
		City.City.Request = request;
		CleanExit.Release();
		from.GetTree().ChangeSceneToFile("res://Ui/city.tscn");
	}
}
