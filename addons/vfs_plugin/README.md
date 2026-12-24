# VFS Plugin

Uses the original Pharaoh images in the editor and in the game without exporting PNG. The scenes store only the
store only the path, so no copyrighted asset enters the repository.

    vfs://AbuSimbelDummy.sg3/dummy/201.png
          file               group index of the image in the .sg3

- The `.sg3` and `.555` files are read from the Pharaoh folder, chosen on the first run of the game or in the editor's "Pharaoh" panel.
- The group is optional. For files such as `SprMain.sg3`, which do not state groups, use
  `vfs://SprMain.sg3/5.png`.
- Case does not matter in the file and in the group.

## In the editor

Enable the plugin in Project Settings > Plugins. The **Pharaoh** panel shows the thumbnails: drag
one to a texture property, or double-click it to copy the path.

## In code

    GD.Load<Texture2D>("vfs://Pharaoh_Unloaded.sg3/FE_History/657.png");

## Without the game files

The scene opens with an empty texture in place, and saving it keeps the paths.
