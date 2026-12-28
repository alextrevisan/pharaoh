using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>
/// First scene of the game: asks for the Pharaoh folder and moves on to the splash screen.
/// On later runs it moves straight on, unless the folder is gone.
/// </summary>
public partial class ChooseGameFolder : Control
{
	private Label _status;

	public override void _Ready()
	{
		if (GameFolder.Root != null)
		{
			Visible = false;
			Callable.From(OpenGame).CallDeferred();
			return;
		}

		_status = GetNode<Label>("%Status");
		var dialog = GetNode<FileDialog>("%FolderDialog");
		dialog.DirSelected += OnDirSelected;
		GetNode<Button>("%Choose").Pressed += () => dialog.PopupCentered();
		GetNode<Button>("%Quit").Pressed   += () => GetTree().Quit();
	}

	private void OnDirSelected(string directory)
	{
		if (!GameFolder.TrySet(directory))
		{
			_status.Text = GameText.Own("Pharaoh was not found in:\n{0}", directory);
			return;
		}

		GameCursor.Instance.Reload();
		GameIcon.Show();
		OpenGame();
	}

	private async void OpenGame()
	{
		Videos.Prepare();
		await VideoScreen.Play(this, Videos.Intro);
		GetTree().ChangeSceneToFile("res://Ui/spash_screen.tscn");
	}
}
