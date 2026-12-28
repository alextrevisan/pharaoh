using System;
using System.IO;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Lists the saved games of the family open in FamilyHome, to load one or only to delete them.</summary>
public partial class LoadGameDialog : Control
{
	public event Action Closed;

	private bool _isToDelete;

	private string[] _saves;
	private TextList _list;
	private Button   _proceed;
	private Button   _delete;

	/// <summary>Opens the list to delete games.</summary>
	public static void OpenToDelete(Node parent)
	{
		var dialog = GD.Load<PackedScene>("res://Ui/load_game_dialog.tscn").Instantiate<LoadGameDialog>();
		dialog._isToDelete = true;
		parent.AddChild(dialog);
	}

	public override void _Ready()
	{
		_list    = GetNode<TextList>("%SaveList");
		_proceed = GetNode<Button>("%Proceed");
		_delete  = GetNode<Button>("%Delete");

		var title  = GetNode<Label>("%Title");
		title.Text = _isToDelete ? GameText.Get(43, 6, "Delete a file") : GameText.Get(43, 1, "Loading saved game");
		_delete.Visible = !_isToDelete;

		_list.ItemSelected  += _ => UpdateButtons();
		_list.ItemActivated += _ => Proceed();
		_proceed.Pressed    += Proceed;
		_delete.Pressed     += ConfirmDelete;
		GetNode<Button>("%Cancel").Pressed += Close;

		Populate();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		// Otherwise the screen below would go back too.
		GetViewport().SetInputAsHandled();
		Close();
	}

	private string Selected => _list.Selected < 0 ? null : _saves[_list.Selected];

	private void Populate()
	{
		_saves = SaveManager.GetSaves(FamilyHome.FamilyName);
		_list.Items = Array.ConvertAll(_saves, Path.GetFileNameWithoutExtension);
		UpdateButtons();
	}

	private void UpdateButtons()
	{
		_delete.Disabled  = Selected == null || !SaveManager.MayDeleteSave(Selected);
		_proceed.Disabled = _isToDelete ? _delete.Disabled : Selected == null;
	}

	private void Proceed()
	{
		if (_proceed.Disabled) return;
		if (_isToDelete) ConfirmDelete();
		else Load();
	}

	private void Load()
	{
		if (Selected is { } save) GameLauncher.Start(this, new LoadSave(save));
	}

	private void ConfirmDelete()
	{
		if (Selected is not { } save) return;

		ConfirmDialog.AskDelete(this, GameText.Get(43, 6, "Delete a file"),
			GameText.Own("Delete {0}?", Path.GetFileNameWithoutExtension(save)), () =>
			{
				File.Delete(save);
				Populate();
			});
	}

	private void Close()
	{
		Closed?.Invoke();
		QueueFree();
	}
}
