using System;
using Godot;

namespace pharaoh.Scripts.View;

/// <summary>Modal question of confirm_dialog.tscn and delete_dialog.tscn. The right button cancels.</summary>
public partial class ConfirmDialog : Control
{
	[Signal] public delegate void ConfirmedEventHandler();
	[Signal] public delegate void CancelledEventHandler();

	/// <summary>Yes/No question; calls onConfirm if the answer is Yes, and onCancel if it is not.</summary>
	public static ConfirmDialog Ask(Node parent, string title, string message, Action onConfirm, Action onCancel = null) =>
		Open("res://Ui/confirm_dialog.tscn", parent, title, message, onConfirm, onCancel);

	/// <summary>Like Ask, in the format the original uses for deleting and for notices.</summary>
	public static ConfirmDialog AskDelete(Node parent, string title, string message, Action onConfirm) =>
		Open("res://Ui/delete_dialog.tscn", parent, title, message, onConfirm);

	/// <summary>Notice with a single button.</summary>
	public static void ShowNotice(Node parent, string title, string message)
	{
		var dialog = AskDelete(parent, title, message, () => { });
		dialog.GetNode<CanvasItem>("%No").Visible = false;
	}

	private static ConfirmDialog Open(string scene, Node parent, string title, string message, Action onConfirm, Action onCancel = null)
	{
		var dialog = GD.Load<PackedScene>(scene).Instantiate<ConfirmDialog>();
		dialog.GetNode<Label>("%Title").Text   = title;
		dialog.GetNode<Label>("%Message").Text = message;
		dialog.Confirmed += () => onConfirm();
		if (onCancel != null) dialog.Cancelled += () => onCancel();
		parent.AddChild(dialog);
		return dialog;
	}

	public override void _Ready()
	{
		GetNode<BaseButton>("%Yes").Pressed += () => Close(SignalName.Confirmed);
		GetNode<BaseButton>("%No").Pressed  += () => Close(SignalName.Cancelled);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		// Otherwise the screen below would go back too.
		GetViewport().SetInputAsHandled();
		Close(SignalName.Cancelled);
	}

	private void Close(StringName answer)
	{
		EmitSignal(answer);
		QueueFree();
	}
}
