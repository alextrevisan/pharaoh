using System.Collections.Generic;
using System.IO;
using Godot;
using Pharaoh.Core.Formats;

namespace pharaoh.Scripts.Core;

/// <summary>The mouse pointers of the game, taken from its program. Without it, the pointer of the system stays.</summary>
public partial class GameCursor : Node
{
	/// <summary>Numbers of the pointers in the program.</summary>
	public const int Pointer = 102, Hoe = 130;

	public static GameCursor Instance { get; private set; }

	private sealed record Shape(ImageTexture Texture, Vector2 HotSpot);

	private Dictionary<int, Shape> _shapes;

	/// <summary>Number of the pointer in use, or 0 for the one of the system.</summary>
	public int Shown { get; private set; }

	public override void _Ready()
	{
		Instance = this;
		Use(Pointer);
	}

	/// <summary>The folder of the game was chosen or changed.</summary>
	public void Reload()
	{
		_shapes = null;
		Shown = 0;
		Use(Pointer);
	}

	public void Use(int number)
	{
		if (number == Shown || (_shapes ??= Read()) == null || !_shapes.TryGetValue(number, out var shape)) return;
		Input.SetCustomMouseCursor(shape.Texture, Input.CursorShape.Arrow, shape.HotSpot);
		Shown = number;
	}

	/// <summary>What the pointer looks like, or null without the program of the game.</summary>
	public Texture2D PictureOf(int number) => (_shapes ??= Read())?.GetValueOrDefault(number)?.Texture;

	private static Dictionary<int, Shape> Read()
	{
		if (GameFolder.Resolve(PharaohFiles.Program) is not { } program) return null;
		var cursors = ExeCursors.Read(File.ReadAllBytes(program));
		var shapes  = new Dictionary<int, Shape>();
		foreach (var (number, cursor) in cursors)
		{
			using var image = Image.CreateFromData(cursor.Width, cursor.Height, false, Image.Format.Rgba8, cursor.Pixels);
			shapes[number] = new Shape(ImageTexture.CreateFromImage(image), new Vector2(cursor.HotX, cursor.HotY));
		}
		return shapes;
	}
}
