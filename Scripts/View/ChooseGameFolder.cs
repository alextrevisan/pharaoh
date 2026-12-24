using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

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
			_status.Text = $"Pharaoh was not found in:\n{directory}";
			return;
		}

		// These autoloads started without the game files.
		FontManager.Instance.LoadFonts();
		ThemeManager.Instance.Apply();
		OpenGame();
	}

	private void OpenGame() => GetTree().ChangeSceneToFile("res://Ui/spash_screen.tscn");
}
