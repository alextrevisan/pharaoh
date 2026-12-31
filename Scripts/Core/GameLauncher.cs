using System;
using System.Threading.Tasks;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.City;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.Core;

public abstract record StartRequest;
public record LoadSave(string Path)       : StartRequest;
/// <summary>The savings are what the family has from the mission before.</summary>
public record StartMission(int MissionId, int Savings = 0) : StartRequest;
public record StartMap(string Path)       : StartRequest;

/// <summary>Single point through which the menus start a game. The city loads behind the scenes, under a screen that says so, or before that if the menus know which one it will be.</summary>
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
		if (city.File.Mission < 0) return; // only the missions of the campaign leave anything
		_heirlooms.Take(city, leavesMonuments: Keeps(city.File.Mission, Left) == '1');
	}

	/// <summary>A city that loads, or has loaded, for a request.</summary>
	private sealed record Loading(StartRequest Request, int Difficulty, Task<(SavedCity City, TerrainTiles Tiles)> Work);

	private static Loading _prepared;
	private static bool _isSceneAsked;

	/// <summary>Loads what the player is about to start while they do something else, so that <see cref="Start"/> does not have to.</summary>
	public static void Prepare(StartRequest request)
	{
		if (_isLoading || _prepared?.Request == request && _prepared.Difficulty == SettingsManager.Instance.Difficulty) return;
		_prepared = Begin(request, _prepared?.Request == request ? _prepared : null);
	}

	/// <summary>What was asked for has loaded, and starts at once.</summary>
	public static bool IsReady => _prepared is { Work.IsCompletedSuccessfully: true } && !IsSceneLoading;

	/// <summary>The player went elsewhere.</summary>
	public static void Forget() => _prepared = null;

	/// <param name="other">The same at another level of difficulty, which has the same pictures.</param>
	private static Loading Begin(StartRequest request, Loading other = null)
	{
		if (other == null) CleanExit.Release();
		if (!_isSceneAsked) ResourceLoader.LoadThreadedRequest(CityScene);
		_isSceneAsked = true;
		var reader = ReaderOf(request);
		return new Loading(request, SettingsManager.Instance.Difficulty, Errands.Run(() =>
		{
			var tiles = other?.Work.Result.Tiles;
			EventTexts.Prepare();
			if (reader() is not { } city) return default;
			city.Map.LaySand();
			return (city, tiles ?? CityTerrain.TilesOf(city.Map, city.MonumentsInView));
		}));
	}

	private static bool IsSceneLoading => ResourceLoader.LoadThreadedGetStatus(CityScene) == ResourceLoader.ThreadLoadStatus.InProgress;

	public static async void Start(Node from, StartRequest request)
	{
		if (_isLoading) return;
		_isLoading = true;
		var tree    = from.GetTree();
		var loading = _prepared?.Request == request && _prepared.Difficulty == SettingsManager.Instance.Difficulty ? _prepared : null;
		_prepared = null;
		LoadingScreen screen = null;
		try
		{
			if (loading is not { Work.IsCompletedSuccessfully: true } || IsSceneLoading)
			{
				screen = LoadingScreen.Open(from, request is LoadSave);
				// The screen has to be drawn before anything else.
				for (int i = 0; i < 2; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			}
			loading ??= Begin(request);
			var (game, tiles) = await loading.Work;
			while (IsSceneLoading) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			var scene = (PackedScene)ResourceLoader.LoadThreadedGet(CityScene);
			_isSceneAsked = false;

			if (game == null)
			{
				screen?.Close();
				ConfirmDialog.ShowNotice(from, GameText.Own("Map not available"), request is LoadSave ? GameText.Own("This saved game could not be read.") : GameText.Own("The map of this mission could not be read."));
				return;
			}
			if (request is LoadSave) SettingsManager.Instance.Difficulty = game.Difficulty; // the level goes with the saved game
			else SettingsManager.Instance.GameSpeed = GameSpeed.Default; // whatever the last city needed, such as to go slower in an attack
			(City.City.Game, City.City.Request, City.City.Tiles) = (game, request, tiles);
			tree.ChangeSceneToPacked(scene);
			// The new scene comes at the end of the frame, and shows up in the next one.
			for (int i = 0; i < 2; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			screen?.Close();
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
					var city = CityStart.OfMission(campaign, mission.MissionId, difficulty, savings);
					if (city != null) _heirlooms.GiveTo(city, heritage, keepsTroops);
					return city;
				};
			case StartMap file: return () => StandaloneMap.Start(file.Path, campaign, difficulty);
			default: return () => null;
		}
	}
}
