using Godot;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.Core;

public abstract record StartRequest;
public record LoadSave(string Path)       : StartRequest;
public record StartMission(int MissionId) : StartRequest;
public record StartMap(string Path)       : StartRequest;

/// <summary>Single point through which the menus start a game.</summary>
public static class GameLauncher
{
	// The city does not exist yet: for now this only says so.
	public static void Start(Node from, StartRequest request)
	{
		GD.Print($"GameLauncher: {request}");
		ConfirmDialog.ShowNotice(from, "Not available yet", "The city itself has not been implemented yet.");
	}
}
