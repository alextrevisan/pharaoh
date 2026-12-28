using System;
using System.IO;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Saves the open city among the family's games, under a new name or over another one.</summary>
public partial class SaveGameDialog : Control
{
	private const string DefaultName = "My Egyptian City";

	private TextList _list;
	private LineEdit _name;
	private Button   _proceed;

	public override void _Ready()
	{
		_list    = GetNode<TextList>("%SaveList");
		_name    = GetNode<LineEdit>("%FileName");
		_proceed = GetNode<Button>("%Proceed");

		GetNode<Label>("%Title").Text = GameText.Get(43, 0, "Saving your city");
		_list.Items = Array.ConvertAll(SaveManager.GetSaves(FamilyHome.FamilyName), Path.GetFileNameWithoutExtension);

		_list.ItemSelected  += index => { if (index >= 0) _name.Text = _list.Items[index]; UpdateButton(); };
		_name.TextChanged   += _ => UpdateButton();
		_name.TextSubmitted += _ => Save();
		_proceed.Pressed    += Save;
		GetNode<Button>("%Cancel").Pressed += QueueFree;

		_name.Text = DefaultName;
		_name.GrabFocus();
		_name.CaretColumn = _name.Text.Length;
		UpdateButton();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	// Same rules as the family name: both become file names.
	private void UpdateButton() => _proceed.Disabled = !FamilyName.IsValid(_name.Text);

	private void Save()
	{
		if (_proceed.Disabled) return;
		string path = SaveManager.SavePath(FamilyHome.FamilyName, _name.Text.Trim());
		if (!File.Exists(path))
		{
			Write(path);
			return;
		}
		_name.ReleaseFocus(); // or Enter would ask again
		ConfirmDialog.Ask(this, GameText.Own("Replace saved game"), GameText.Own("There is a game with this name. Replace it?"), () => Write(path));
	}

	private void Write(string path)
	{
		try
		{
			City.City.Game.Save(path);
			QueueFree();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			ConfirmDialog.ShowNotice(this, GameText.Own("Game not saved"), GameText.Own("The file could not be written."));
		}
	}
}
