using System;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A choice about the money of the family. The right button and the cancel button close it.</summary>
public abstract partial class FamilyDialog : Control
{
	private const int Texts = 52;

	/// <summary>The player chose something, and what the family or the city has changed.</summary>
	public event Action Done;

	/// <summary>Opens the dialog over the report.</summary>
	public static void Open(string scene, Node parent, Family family, Action onDone)
	{
		var dialog = GD.Load<PackedScene>($"res://Ui/{scene}.tscn").Instantiate<FamilyDialog>();
		dialog.Done += onDone;
		parent.AddChild(dialog);
		var cancel = dialog.GetNode<Button>("%Cancel");
		cancel.Text     = GameText.Get(13, 4, "Cancel");
		cancel.Pressed += dialog.QueueFree;
		dialog.Show(family);
	}

	protected abstract void Show(Family family);

	protected void Finish()
	{
		Done?.Invoke();
		QueueFree();
	}

	protected void Write(string path, string text) => GetNode<Label>(path).Text = text;
	protected static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
	protected static string Tip(int line) => GameText.Get(68, line, string.Empty);
	protected static string Deben(int amount) => $"{Numbers.Of(amount)} {GameText.Get(6, 0, "Db")}";

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
