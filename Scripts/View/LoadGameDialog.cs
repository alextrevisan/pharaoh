using System;
using System.IO;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Lists the saved games of the family open in FamilyHome.</summary>
public partial class LoadGameDialog : Control
{
	public event Action Closed;

	private string[] _saves;
	private ItemList _list;
	private Button   _proceed;
	private Button   _delete;

	public override void _Ready()
	{
		_list    = GetNode<ItemList>("%SaveList");
		_proceed = GetNode<Button>("%Proceed");
		_delete  = GetNode<Button>("%Delete");

		var title  = GetNode<Label>("%Title");
		title.Text = GameText.Get(43, 1, "Loading saved game");
		title.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnLight));

		_list.ItemSelected  += _ => UpdateButtons();
		_list.ItemActivated += _ => Load();
		_proceed.Pressed    += Load;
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

	private string Selected => _list.GetSelectedItems() is { Length: > 0 } items ? _saves[items[0]] : null;

	private void Populate()
	{
		_saves = SaveManager.GetSaves(FamilyHome.FamilyName);
		_list.Clear();
		foreach (string save in _saves)
			_list.AddItem(Path.GetFileNameWithoutExtension(save));
		UpdateButtons();
	}

	private void UpdateButtons() => _proceed.Disabled = _delete.Disabled = Selected == null;

	private void Load()
	{
		if (Selected is { } save) GameLauncher.Start(this, new LoadSave(save));
	}

	private void ConfirmDelete()
	{
		if (Selected is not { } save) return;

		ConfirmDialog.Ask(this, GameText.Get(43, 6, "Delete a file"),
			$"Delete {Path.GetFileNameWithoutExtension(save)}?", () =>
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
