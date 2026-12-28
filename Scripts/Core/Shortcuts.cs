using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.City;

namespace pharaoh.Scripts.Core;

/// <summary>Something that a key does. The player may give it another key, or none.</summary>
/// <param name="Id">How the settings know it.</param>
/// <param name="Usual">The keys that it has until the player chooses.</param>
public sealed record KeyAction(string Id, string Group, string Name, params Key[] Usual);

/// <summary>The keys of the city: those of the original, and others that the player may choose.</summary>
public static class Shortcuts
{
	public const string Pause = "pause", Faster = "faster", Slower = "slower", Undo = "undo", QuickSave = "quick_save", QuickLoad = "quick_load", Save = "save", Load = "load",
		Picture = "picture", Screen = "screen", MinimapPicture = "minimap_picture", FullScreen = "full_screen", Grid = "grid", Turn = "turn", Clone = "clone", Close = "close", LastOverlay = "last_overlay", Kingdom = "kingdom", TurnLeft = "turn_left", TurnRight = "turn_right", North = "north";
	// These are followed by a number.
	public const string GoTo = "go_to:", Mark = "mark:", Overlay = "overlay:", Overseer = "overseer:", Category = "category:", Build = "build:";

	private const int BuildingNames = 28, Overseers = 4; // text sections
	private const Key Control = (Key)KeyModifierMask.MaskCtrl, Shift = (Key)KeyModifierMask.MaskShift, Alt = (Key)KeyModifierMask.MaskAlt, Pad = (Key)KeyModifierMask.MaskKpad;

	private static readonly Dictionary<Overlay, Key> OverlayKeys = new()
	{
		[Pharaoh.Core.Simulation.Overlay.Crime] = Key.C, [Pharaoh.Core.Simulation.Overlay.Damage] = Key.D, [Pharaoh.Core.Simulation.Overlay.Fire] = Key.F,
		[Pharaoh.Core.Simulation.Overlay.HiddenCliffs] = Key.H, [Pharaoh.Core.Simulation.Overlay.Problems] = Key.T, [Pharaoh.Core.Simulation.Overlay.Water] = Key.W,
		[Pharaoh.Core.Simulation.Overlay.Taxes] = Shift | Key.X, [Pharaoh.Core.Simulation.Overlay.Malaria] = Key.Y, [Pharaoh.Core.Simulation.Overlay.Disease] = Key.Z,
	};

	// In the order of the menu, as in Augustus. It also has - and = for the next two, which here change the speed.
	private static readonly Key[][] OverseerKeys =
	[
		[Key.Key1, Key.Kp1], [Key.Key2, Key.Kp2], [Key.Key3, Key.Kp3], [Key.Key4, Key.Kp4], [Key.Key5, Key.Kp5],
		[Key.Key6, Key.Kp6], [Key.Key7, Key.Kp7], [Key.Key8, Key.Kp8], [Key.Key9, Key.Kp9], [Key.Key0, Key.Kp0],
	];
	private static readonly Key[] MarkKeys = [Key.F1, Key.F2, Key.F3, Key.F4];

	private static KeyAction[] _all; // in the current language

	static Shortcuts() => Language.Changed += () => _all = null;

	/// <summary>All that a key can do, in groups.</summary>
	public static IReadOnlyList<KeyAction> All => _all ??= [.. OfGame(), .. OfMap(), .. OfBuilding(), .. OfOverlays(), .. OfOverseers(), .. OfBuildings()];

	private static IEnumerable<KeyAction> OfGame() =>
	[
		new(Pause, "Game", "Pause", Key.P), new(Faster, "Game", "Faster", Key.Equal, Key.Plus, Key.KpAdd, Key.Bracketright, Key.Pageup), new(Slower, "Game", "Slower", Key.Minus, Key.KpSubtract, Key.Bracketleft, Key.Pagedown),
		new(QuickSave, "Game", "Quick save", Key.F5), new(QuickLoad, "Game", "Quick load", Key.F9), new(Save, "Game", "Save game", Control | Key.S), new(Load, "Game", "Load game", Control | Key.O),
		new(FullScreen, "Game", "Full screen or window", Key.F6, Alt | Key.Enter),
		new(Screen, "Game", "Picture of the screen", Key.F12), new(Picture, "Game", "Picture of the whole city", Control | Key.F12), new(MinimapPicture, "Game", "Picture of the map of the city", Shift | Key.F12),
	];

	private static IEnumerable<KeyAction> OfMap() =>
		MarkKeys.Select((key, i) => new KeyAction($"{GoTo}{i}", "Map", GameText.Own("Go to bookmark {0}", i + 1), key))
			.Concat(MarkKeys.Select((key, i) => new KeyAction($"{Mark}{i}", "Map", GameText.Own("Set bookmark {0}", i + 1), Control | key, Alt | key)))
			.Append(new KeyAction(TurnLeft, "Map", "Turn the view counter-clockwise", Key.Home)).Append(new KeyAction(TurnRight, "Map", "Turn the view clockwise", Key.End)).Append(new KeyAction(North, "Map", "Look from the north"))
			.Append(new KeyAction(Kingdom, "Map", "Map of the kingdom")).Append(new KeyAction(Grid, "Map", "Show or hide the grid"));

	private static IEnumerable<KeyAction> OfBuilding() =>
	[
		new(Turn, "Building", "Turn", Key.R), new(Clone, "Building", "Build another of what is under the mouse", Key.Q), new(Close, "Building", "Disable or enable the building under the mouse", Key.X),
		new(Undo, "Building", "Undo", Control | Key.Z),
	];

	private static IEnumerable<KeyAction> OfOverlays() =>
		OverlayMenu.Entries.Append(OverlayMenu.Others).SelectMany(entry => entry.Items.Count == 0 ? [(Overlay)entry.Name] : entry.Items).Where(overlay => overlay != Pharaoh.Core.Simulation.Overlay.Normal)
			.Select(overlay => new KeyAction($"{Overlay}{(int)overlay}", "Overlays", OverlayList.NameOf(overlay), OverlayKeys.TryGetValue(overlay, out var key) ? [key] : []))
			.Prepend(new KeyAction(LastOverlay, "Overlays", "Last overlay, or the whole city", Key.Space));

	private static IEnumerable<KeyAction> OfOverseers() => Enumerable.Range(0, City.Overseers.Monuments + 1)
		.Select(i => new KeyAction($"{Overseer}{i}", "Overseers", GameText.Get(Overseers, i + 1, $"Overseer {i + 1}"), i < OverseerKeys.Length ? OverseerKeys[i] : []));

	private static IEnumerable<KeyAction> OfBuildings()
	{
		const int categories = 68, first = 20;
		for (int i = 0; i < BuildingMenu.Categories; i++) yield return new KeyAction($"{Category}{i}", "Construction menus", GameText.Get(categories, first + i, $"Menu {i + 1}"));
		foreach (int type in BuildingMenu.All) yield return new KeyAction($"{Build}{type}", "Buildings", GameText.Get(BuildingNames, type, $"Building {type}"));
	}

	/// <summary>The keys that do it now.</summary>
	public static IReadOnlyList<Key> KeysOf(KeyAction shortcut, IReadOnlyDictionary<string, string> chosen) =>
		!chosen.TryGetValue(shortcut.Id, out string name) ? shortcut.Usual : name.Length == 0 ? [] : [OS.FindKeycodeFromString(name)];

	/// <summary>What the key that was pressed does, or null. Whatever does not ask for Shift works with it too.</summary>
	public static string Find(InputEventKey pressed)
	{
		var key    = KeyOf(pressed);
		var chosen = SettingsManager.Instance.Keys;
		return Doing(key) ?? ((key & Shift) != 0 ? Doing(key & ~Shift) : null);

		string Doing(Key wanted) => All.FirstOrDefault(shortcut => MayDo(shortcut) && KeysOf(shortcut, chosen).Contains(wanted))?.Id
			?? (wanted == Key.X && !chosen.ContainsKey(Taxes) ? Taxes : null); // as in the original, while X does nothing else
	}

	private static readonly string Taxes = $"{Overlay}{(int)Pharaoh.Core.Simulation.Overlay.Taxes}";

	/// <summary>Buildings are only disabled if the player wants to have that in the game.</summary>
	private static bool MayDo(KeyAction shortcut) => shortcut.Id != Close || SettingsManager.Instance.ClosesBuildings;

	/// <summary>The key with Control, Shift and the others that were held with it.</summary>
	public static Key KeyOf(InputEventKey pressed) => pressed.GetKeycodeWithModifiers() & ~Pad;

	public static string NameOf(Key key) => OS.GetKeycodeString(key);

	/// <summary>The number after one of the beginnings above.</summary>
	public static bool Is(string shortcut, string kind, out int number)
	{
		number = 0;
		return shortcut.StartsWith(kind) && int.TryParse(shortcut.AsSpan(kind.Length), out number);
	}
}
