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

	private IReadOnlyDictionary<int, ExeCursor> _cursors;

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
		_cursors = null;
		Shown = 0;
		Use(Pointer);
	}

	public void Use(int number)
	{
		if (number == Shown) return;
		if (_cursors == null)
		{
			if (GameFolder.Resolve(PharaohFiles.Program) is not { } program) return;
			_cursors = ExeCursors.Read(File.ReadAllBytes(program));
		}
		if (!_cursors.TryGetValue(number, out var cursor)) return;
		using var image = Image.CreateFromData(cursor.Width, cursor.Height, false, Image.Format.Rgba8, cursor.Pixels);
		Input.SetCustomMouseCursor(ImageTexture.CreateFromImage(image), Input.CursorShape.Arrow, new Vector2(cursor.HotX, cursor.HotY));
		Shown = number;
	}
}
