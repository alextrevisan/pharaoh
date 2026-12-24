using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class SpashScreen : Control
{
	public override void _Ready() => SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true })
		{
			GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
		}
	}
}
