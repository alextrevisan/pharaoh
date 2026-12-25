using System.IO;
using System.Linq;
using Godot;
using Pharaoh.Core.Formats;

namespace pharaoh.Scripts.Core;

/// <summary>The icon of the game, taken from its folder: the large one of the GOG release or, without it, that of the program.</summary>
public static class GameIcon
{
	/// <summary>Null if the folder was not chosen yet, or has none.</summary>
	public static Image Read()
	{
		if (GameFolder.Root is not { } root) return null;
		foreach (string file in Directory.EnumerateFiles(root, "goggame-*.ico").Order())
		{
			var image = new Image();
			if (IconFile.PngOf(File.ReadAllBytes(file)) is { } png && image.LoadPngFromBuffer(png) == Error.Ok) return image;
		}
		return GameFolder.Resolve(PharaohFiles.Program) is { } program && ExeCursors.ReadIcon(File.ReadAllBytes(program)) is { } icon
			? Image.CreateFromData(icon.Width, icon.Height, false, Image.Format.Rgba8, icon.Pixels) : null;
	}

	/// <summary>Puts it on the window.</summary>
	public static void Show()
	{
		if (DisplayServer.HasFeature(DisplayServer.Feature.Icon) && Read() is { } image) DisplayServer.SetIcon(image);
	}
}
