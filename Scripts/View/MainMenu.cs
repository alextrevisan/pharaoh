using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class MainMenu : Control
{
	public override void _Ready()
	{
		SoundManager.Instance.PlayMusic(PharaohFiles.MenuMusic);

		GetNode<Button>("%Play").Pressed             += () => GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
		GetNode<Button>("%GreatestFamilies").Pressed += () => GetTree().ChangeSceneToFile("res://Ui/greatest_families.tscn");
		GetNode<Button>("%Options").Pressed          += () => AddChild(GD.Load<PackedScene>("res://Ui/options_dialog.tscn").Instantiate());
		GetNode<Button>("%Videos").Pressed           += () => GetTree().ChangeSceneToFile("res://Ui/video_gallery.tscn");
		GetNode<Button>("%Quit").Pressed             += () => GetTree().Quit();
	}
}
