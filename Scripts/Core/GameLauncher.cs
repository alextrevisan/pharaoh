using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core.Data;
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
		if (request is LoadSave)
		{
			ConfirmDialog.ShowNotice(from, "Not available yet", "Saved games can not be opened yet.");
			return;
		}

		var (map, scenario) = request switch
		{
			StartMission mission => (ScenarioFile.LoadMissionTerrain(GameFolder.Resolve(PharaohFiles.Scenarios) ?? string.Empty, mission.MissionId),
				MissionData.GetScenario(mission.MissionId)),
			StartMap file => (ScenarioFile.LoadMapTerrain(file.Path), ScenarioFile.LoadMap(file.Path)),
			_             => (null, null),
		};
		if (map == null)
		{
			ConfirmDialog.ShowNotice(from, "Map not available", "The map of this mission could not be read.");
			return;
		}

		City.City.Map      = map;
		City.City.Scenario = scenario;
		City.City.Request  = request;
		from.GetTree().ChangeSceneToFile("res://Ui/city.tscn");
	}
}
