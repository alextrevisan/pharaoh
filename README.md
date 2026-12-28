# Pharaoh <img src="packaging/pharaoh.svg" width="48" alt="">

[![Build](https://github.com/alextrevisan/pharaoh/actions/workflows/build.yml/badge.svg)](https://github.com/alextrevisan/pharaoh/actions/workflows/build.yml)

An open source engine for *Pharaoh* (1999) and its expansion *Cleopatra*, made with Godot and C#.
=======

| Platform | Latest version |
|----------|----------------|
| Windows - 64 bit | [Download](https://github.com/alextrevisan/pharaoh/releases/latest/download/pharaoh-windows-x86_64.zip) |
| Linux AppImage | [Download](https://github.com/alextrevisan/pharaoh/releases/latest/download/pharaoh-linux-x86_64.AppImage) |
| Mac | [Download](https://github.com/alextrevisan/pharaoh/releases/latest/download/pharaoh-macos.zip) |

What changed in each one is in the [releases](https://github.com/alextrevisan/pharaoh/releases).

The aim of this project is to play Pharaoh on current computers as close as possible to the original, with optional
enhancements to the interface and to the gameplay. It is to Pharaoh what
[Augustus](https://github.com/Keriew/augustus) is to Caesar 3, the project that inspired it. It shares no code with it.

![A city, with the ratings in the top bar and its summary in the control panel](doc/pictures/city.webp)

**This project requires the original assets (graphics, sounds, texts, maps) from Pharaoh to run.** They are not included,
and you need your own copy of the game, which is still sold in digital stores.

It is still in development. Missions of the campaign are being tested one by one, so expect to find bugs in the later ones.

## Enhancements

| | |
|---|---|
| ![A firehouse before it is built](doc/pictures/building.webp)<br>What a building reaches, and the roads that its walkers serve | ![A company of archers](doc/pictures/troops.webp)<br>Companies commanded from the control panel |
| ![The panel of a storage yard](doc/pictures/stores.webp)<br>Who may use each storage yard and granary | ![The overlay of mood](doc/pictures/overlay.webp)<br>More overlays, such as the mood of the houses |
| ![The map of the kingdom](doc/pictures/kingdom.webp)<br>The cities beside the map of the kingdom, and animated trade routes | ![The settings of the game](doc/pictures/settings.webp)<br>Each option is turned on by itself. Here, in Brazilian Portuguese |

Always there:

- English and Brazilian Portuguese for what this project adds, and [any other language](translations/README.md) with a single file
- Any resolution, with the map and the interface at their original size
- Window, full screen or exclusive full screen, and the window opens as you left it
- The city of a mission loads while you read its briefing
- The game asks before replacing a saved game
- Zoom with the mouse wheel or the `+` and `-` keys, only on the map
- The pyramid beside the date turns the view to the four sides, as in the original, and so do `Home` and `End`
- `R` rotates what can be rotated before it is built, and `Q` builds another of what is under the mouse
- Every key can be changed in *Hotkeys*, also for buildings and overseers that have none
- Quick save (`F5`) and quick load (`F9`)
- Four bookmarks: `Ctrl+F1` to `Ctrl+F4` set them, `F1` to `F4` go back to them
- `F12` takes a picture of the screen, `Ctrl+F12` of the whole city and `Shift+F12` of its map
- The usual keys are those of Augustus, except `-` and `=`, which change the speed

Each of these can be turned on in *Game settings*. With none of them, the game is meant to play like the original:

- **Global labor pool**: buildings get workers without houses nearby
- **Forced walkers**: whoever serves the streets goes around the block instead of wandering. A roadblock on the way around does not stop them, but one that closes a street does
- **Reach of a building**: where it is pleasant or not, and where water gets, while you choose its place
- **Paths of walkers**: the roads that they serve, darker where they pass more often
- **Clear trees when building**
- **New stores accept nothing** until you say what to take
- **Grid**, over the map or only around what you build, and the **size of the area** that you drag
- **Disable buildings** without demolishing them, also with `X`
- **Copy special orders** from a granary, storage yard or bazaar to others
- **Choose who may use each store**: bazaars, caravans, ships, recruiters, workshops, monuments, festivals, tombs, requests and other stores, each with a button in the panel of the storage yard or granary
- **More information in the top bar**: ratings with their goals, health of the city and family savings. A click leads to the overseer
- **More overlays**: efficiency, employment, mood, food stocks and disabled buildings
- **More details from the overseers**: the houses of each level, and how far prosperity can go with them
- **The last 5 autosaves** instead of one
- **What you clear in red**, and the building that you look at highlighted
- **Messages as alerts** that open with a click, instead of stopping the game
- **Send what is asked for from its message**, which comes on the day that there is enough of it
- **How the map moves**: with or without the edge of the window and the right button, and dragging either way
- **List of cities beside the map of the kingdom**: what they trade, how much of it was traded, profit, funds and prices. It can be sorted and filtered, and opens routes
- **Animated trade routes**
- **Separators** in large numbers
- **Companies in the control panel**, to command them without a window over the city
- **Slow down when an army arrives**
- **The whole company highlighted** under the mouse
- **Harmless animals make room** for what you build
- **What each building makes**, in the menu of buildings
- **Right button dismisses warnings**, and **messages deleted** after 5 years
- **A saved game for each year**, apart from the autosaves
- **City music in random order**
- **City summary** in the control panel: speed, employment, threats, gods, requests and, if the top bar does not have them, ratings

And in the display options, smoother gradients and the look of an old CRT monitor, both apart for the game and for the
videos, and sharper videos with AMD FSR 1. The videos that your families have come to can be seen again from the main menu.

## Saved games

It loads the saved games of the original and writes them in the same format. Keep a copy of the ones that matter to you.

## Running the game

1. Install Pharaoh, with Cleopatra. The text files next to `Pharaoh.exe` and the `Data` and `Audio` folders are needed.
2. Download this game for your platform from the list above. Alternatively, [build it yourself](doc/BUILDING.md).
3. Run it. The first time, it asks where the folder of Pharaoh is.

Its saves and settings stay in your own data folder, not in that of the original game: `~/.local/share/pharaoh` on Linux,
`%APPDATA%\pharaoh` on Windows and `~/Library/Application Support/pharaoh` on macOS.

- **Windows**: unpack the whole `.zip` and run `pharaoh.exe`. The program is not signed, so Windows may ask for a
  confirmation.
- **Linux**: make the AppImage executable (`chmod +x pharaoh-linux-x86_64.AppImage`) and run it.
- **Mac**: the program is not notarized. If macOS refuses to open it, allow it in *System Settings > Privacy & Security*.

## Bugs

Report them in the [issues](https://github.com/alextrevisan/pharaoh/issues), if possible with a saved game from just
before. Please do not attach files of the original game.

## Contributing

See [how to build it](doc/BUILDING.md). Changes come in pull requests, and each one that is merged becomes a new version.
Do not send graphics, sounds, texts or code of the original game.

## License

[GNU Affero General Public License v3](LICENSE). See also the [notices](NOTICE.md) of what comes with the builds.

This is a fan project, not affiliated with or endorsed by the owners of *Pharaoh*. *Pharaoh* and *Cleopatra* are
trademarks of their owners.
