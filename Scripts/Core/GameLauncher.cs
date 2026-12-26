using System;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.City;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.Core;

public abstract record StartRequest;
public record LoadSave(string Path)       : StartRequest;
/// <summary>The savings are what the family has from the mission before.</summary>
public record StartMission(int MissionId, int Savings = 0) : StartRequest;
public record StartMap(string Path)       : StartRequest;

/// <summary>Single point through which the menus start a game. The city loads behind the scenes, under a screen that says so.</summary>
public static class GameLauncher
{
	private const string CityScene = "res://Ui/city.tscn";
	private const int Carryover = 307; // the section of texts that tells what each mission keeps from the one before

	private static bool _isLoading;

	// Of the savings, the best soldiers, the monuments of the missions before and those of this one for the missions after it.
	private const int Savings = 0, Troops = 1, Received = 2, Left = 3;

	/// <summary>The monuments and soldiers of the cities won since the game was opened, as in the original.</summary>
	private static readonly Heirlooms _heirlooms = new();

	private static char Keeps(int mission, int what) => GameText.Get(Carryover, mission, string.Empty) is var line && what * 2 < line.Length ? line[what * 2] : '0';

	/// <summary>What a city that has just been won leaves for the missions after it.</summary>
	public static void Bequeath(SavedCity city)
	{
		_heirlooms.Take(city, leavesMonuments: Keeps(city.File.Mission, Left) == '1');
	}

	public static async void Start(Node from, StartRequest request)
	{
		if (_isLoading) return;
		_isLoading = true;
		var tree   = from.GetTree();
		var screen = LoadingScreen.Open(from, request is LoadSave);
		try
		{
			var reader = ReaderOf(request);
			var read = () =>
			{
				var city = reader();
				city?.Map.LaySand();
				return city;
			};
			// The screen has to be drawn before anything else.
			for (int i = 0; i < 2; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			CleanExit.Release();
			ResourceLoader.LoadThreadedRequest(CityScene);
			var (game, tiles) = await Errands.Run(() =>
			{
				EventTexts.Prepare();
				return read() is { } city ? (city, CityTerrain.TilesOf(city.Map, city.MonumentsInView)) : default;
			});
			while (ResourceLoader.LoadThreadedGetStatus(CityScene) == ResourceLoader.ThreadLoadStatus.InProgress)
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			var scene = (PackedScene)ResourceLoader.LoadThreadedGet(CityScene);

			if (game == null)
			{
				screen.Close();
				ConfirmDialog.ShowNotice(from, "Map not available", request is LoadSave ? "This saved game could not be read." : "The map of this mission could not be read.");
				return;
			}
			if (request is LoadSave) SettingsManager.Instance.Difficulty = game.Difficulty; // the level goes with the saved game
			(City.City.Game, City.City.Request, City.City.Tiles) = (game, request, tiles);
			tree.ChangeSceneToPacked(scene);
			// The new scene comes at the end of the frame, and shows up in the next one.
			for (int i = 0; i < 2; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			screen.Close();
		}
		catch (Exception e)
		{
			GD.PushError(e.ToString());
			if (GodotObject.IsInstanceValid(screen)) screen.Close();
		}
		finally
		{
			_isLoading = false;
		}
	}

	/// <summary>What reads the city, on any thread: all that belongs to the main one is asked here.</summary>
	private static Func<SavedCity> ReaderOf(StartRequest request)
	{
		string campaign  = GameFolder.Resolve(PharaohFiles.Scenarios) ?? string.Empty;
		var difficulty   = SettingsManager.Instance.Difficulty;
		switch (request)
		{
			case LoadSave save: return () => SavedCity.Load(save.Path);
			case StartMission mission:
				int savings  = Keeps(mission.MissionId, Savings) == '1' ? mission.Savings : 0;
				bool keepsTroops = Keeps(mission.MissionId, Troops) == '1';
				var heritage = Keeps(mission.MissionId, Received) switch { 'V' => Heritage.Valley, 'A' => Heritage.Alexandria, _ => Heritage.None };
				return () =>
				{
					var city = SavedCity.StartMission(campaign, mission.MissionId, difficulty, savings);
					if (city != null) _heirlooms.GiveTo(city, heritage, keepsTroops);
					return city;
				};
			case StartMap file: return () => SavedCity.StartMap(file.Path, campaign, difficulty);
			default: return () => null;
		}
	}
}
