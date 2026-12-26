# VFS Plugin

Uses the original Pharaoh images, fonts and sounds in the editor and in the game without exporting anything. Scenes
store only the path, so no copyrighted asset enters the repository.

    vfs://AbuSimbelDummy.sg3/dummy/201.png
          file               group index of the image in the .sg3

- The `.sg3` and `.555` files are read from the Pharaoh folder, chosen on the first run of the game or in the editor's "Pharaoh" panel.
- The group is optional. For files such as `SprMain.sg3`, which do not state groups, use
  `vfs://SprMain.sg3/5.png`.
- Case does not matter in the file and in the group.

Besides single images there are other addresses, used by the theme:

    vfs://Pharaoh_General.sg3/714-716;721,0,717;720,719,718.png
          several images composed into one: "," separates columns, ";" rows, "0" leaves a gap
          and "a-b" is a range

    vfs://Pharaoh_Fonts.sg3/NormalYellow.fnt
          game font; the names are in Scripts/Core/PharaohFont.cs

    vfs://Audio/Wavs/Button.wav
          .wav or .mp3 sound, by its path from the Pharaoh folder

## Theme

`Ui/pharaoh_theme.tres` defines the fonts, buttons, lists, panels and bars of every screen. It is set
on the root node of each scene in `Ui/`, and changing it updates them all in the editor. The default font
is `Default Font`; the other colors and sizes are variations, chosen in `Theme Type Variation`:
`TitleLabel`, `DarkTitleLabel`, `DarkLabel`, `WhiteLabel`, `YellowLabel`, `BlueLabel`,
`MenuPlaque`, `IconButton` and `InsetPanel`.

Sounds also come from the theme: `BaseButton/sounds/pressed_sound` is the click of every button. They
play on the `Effects` bus, set in Project Settings > Audio > Buses > Gui Theme Bus.

## In the editor

Enable the plugin in Project Settings > Plugins. The **Pharaoh** panel shows the thumbnails: drag
one to a texture property, or double-click it to copy the path.

## In code

    GD.Load<Texture2D>("vfs://Pharaoh_Unloaded.sg3/FE_History/657.png");

## Without the game files

The scene opens with an empty texture in place, and saving it keeps the paths.

## Exporting the game

`export_presets.cfg` has presets for Linux and Windows. Two settings matter:

- `editor/export/convert_text_resources_to_binary` is off in the project settings. With it on, Godot drops the
  `vfs://` references while converting the scenes, and the exported game has no images or fonts.
- The presets leave out `Assets/`, `Data/`, `icon.png` and the text files, which may hold original files. The player
  chooses their own Pharaoh folder on the first run.

Build the C# project and open it in the editor once before exporting, so that the `vfs://` loader is registered.
