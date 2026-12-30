using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The four menus of the top bar. Some items change a setting, and say how it is now.</summary>
internal sealed class CityMenuBar
{
	private const int Tips = 68; // text section
	private const int NoText = int.MaxValue; // of the items that the original does not have

	public event Action NewGame;
	public event Action Replay;
	public event Action DifficultyChosen;
	/// <summary>The player wants to see an overseer, by the place in the menu.</summary>
	public event Action<int> OverseerAsked;

	private readonly MenuBar _bar;
	private readonly CityWindows _windows;

	public CityMenuBar(MenuBar bar, CityWindows windows)
	{
		(_bar, _windows) = (bar, windows);
		// Text section and items, in the order they appear.
		SetUpMenu("File", 1, "File", 51, "Load, save, new game and exit",
			(1, "New game", () => NewGame?.Invoke()), (2, "Replay mission", () => Replay?.Invoke()),
			(3, "Load game", () => Open("load_game_dialog")), (4, "Save game", () => Open("save_game_dialog")),
			(6, "Delete game", () => LoadGameDialog.OpenToDelete(_windows.Place)), (5, "Exit game", AskToQuit));
		SetUpMenu("Options", 2, "Options", 52, "Sound and speed options",
			(1, "Display settings", () => Open("options_dialog")), (2, "Sound settings", () => Open("sound_options")),
			(3, "Speed settings", () => Open("speed_options")), (11, "Popup Messages", () => Open("popup_messages")), (7, "Cities - Egyptian", ToggleNames),
			(6, "Difficulty", ChooseDifficulty), (9, "Autosave - ON", ToggleAutosave), (4, "Pyramid Speedup - OFF", ToggleHelpOfGods),
			(NoText, "Hotkeys", () => Open("shortcuts_dialog")), (NoText, "Game settings", () => Open("game_settings")));
		SetUpMenu("Help", 3, "Help", 53, "Access game help",
			(1, "Help", () => OpenHelp(HelpTopics.Contents)), (4, "Mouse help - FULL", ChangeMouseHelp), (6, "Warnings - ON", ToggleWarnings),
			(7, "About", () => OpenHelp(HelpTopics.About)));
		ShowChoices();
		string[] overseers =
		[
			"Overseer of the Workers", "Overseer of the Military", "Political Overseer", "Ratings Overseer",
			"Overseer of Commerce", "Overseer of the Granaries", "Overseer of Public Health", "Overseer of Learning",
			"Overseer of Diversions", "Overseer of the Temples", "Overseer of the Treasury", "Chief Overseer",
			"Overseer of Monuments",
		];
		SetUpMenu("Overseers", 4, "Overseers", 54, "Go directly to specific overseer reports",
			overseers.Select((name, i) => (i + 1, name, (Action)(() => OverseerAsked?.Invoke(i)))).ToArray());
	}

	private void ToggleNames()      => Choose(settings => settings.UsesClassicalNames = !settings.UsesClassicalNames);
	private void ToggleAutosave()   => Choose(settings => settings.Autosaves = !settings.Autosaves);
	private void ToggleHelpOfGods() => Choose(settings => settings.GodsMayBuild = !settings.GodsMayBuild);
	private void ToggleWarnings()   => Choose(settings => settings.ShowsWarnings = !settings.ShowsWarnings);
	private void ChangeMouseHelp()  => Choose(settings => settings.MouseHelp = settings.MouseHelp == MouseHelp.Full ? MouseHelp.Off : settings.MouseHelp + 1);

	private void Choose(Action<SettingsManager> change)
	{
		change(SettingsManager.Instance);
		SettingsManager.Instance.SaveSettings();
		ShowChoices();
	}

	/// <summary>The items of the menus that change something say how it is now.</summary>
	private void ShowChoices()
	{
		var settings = SettingsManager.Instance;
		Show("Options", 4, 2, settings.UsesClassicalNames ? (8, "Cities - Classical") : (7, "Cities - Egyptian"));
		Show("Options", 6, 2, settings.Autosaves ? (9, "Autosave - ON") : (10, "Autosave - OFF"));
		Show("Options", 7, 2, settings.GodsMayBuild ? (5, "Pyramid Speedup - ON") : (4, "Pyramid Speedup - OFF"));
		Show("Help", 1, 3, settings.MouseHelp switch
		{
			MouseHelp.Off  => (2, "Mouse help - OFF"),
			MouseHelp.Some => (3, "Mouse help - SOME"),
			_              => (4, "Mouse help - FULL"),
		});
		Show("Help", 2, 3, settings.ShowsWarnings ? (6, "Warnings - ON") : (5, "Warnings - OFF"));

		void Show(string menu, int item, int section, (int Line, string Fallback) text) =>
			_bar.GetNode<PopupMenu>(menu).SetItemText(item, GameText.Get(section, text.Line, text.Fallback));
	}

	private void SetUpMenu(string name, int section, string title, int tip, string tipFallback,
		params (int Text, string Fallback, Action Run)[] items)
	{
		var menu = _bar.GetNode<PopupMenu>(name);
		_bar.SetMenuTitle(menu.GetIndex(), GameText.Get(section, 0, title));
		_bar.SetMenuTooltip(menu.GetIndex(), GameText.Get(Tips, tip, tipFallback));
		foreach (var item in items) menu.AddItem(GameText.Get(section, item.Text, item.Fallback));
		menu.IndexPressed += index => items[index].Run();
	}

	private void Open(string scene) => _windows.Open<Control>(scene);

	private void OpenHelp(int topic) => MessageWindow.Open(_windows.Place, topic);

	private void ChooseDifficulty() => _windows.Open<DifficultyOptions>("difficulty_options").Closed += () => DifficultyChosen?.Invoke();

	private void AskToQuit() => ConfirmDialog.Ask(_windows.Place, GameText.Get(5, 0, "Quit"),
		GameText.Get(5, 1, "Leave the Kingdom?"), () => _bar.GetTree().Quit());
}
