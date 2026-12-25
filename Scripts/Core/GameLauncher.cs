using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.Core;

public abstract record StartRequest;
public record LoadSave(string Path)       : StartRequest;
public record StartMission(int MissionId) : StartRequest;
public record StartMap(string Path)       : StartRequest;

/// <summary>Single point through which the menus start a game.</summary>
public static class GameLauncher
{
	public static void Start(Node from, StartRequest request)
	{
		string campaign = GameFolder.Resolve(PharaohFiles.Scenarios) ?? string.Empty;
		var game = request switch
		{
			LoadSave save        => SavedCity.Load(save.Path),
			StartMission mission => SavedCity.StartMission(campaign, mission.MissionId),
			StartMap file        => SavedCity.StartMap(file.Path, campaign),
			_                    => null,
		};
		if (game == null)
		{
			ConfirmDialog.ShowNotice(from, "Map not available", request is LoadSave ? "This saved game could not be read." : "The map of this mission could not be read.");
			return;
		}

		City.City.Game    = game;
		City.City.Request = request;
		CleanExit.Release();
		from.GetTree().ChangeSceneToFile("res://Ui/city.tscn");
	}
}
