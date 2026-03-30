using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Theme;

namespace pharaoh.Scripts.View;

/// <summary>
/// Generic modal confirmation overlay with a title, message, and Yes/No buttons.
/// Instantiate from code, set Title/Message, connect Confirmed/Cancelled, then AddChild.
/// Right-click closes the dialog (same as Cancelled).
/// </summary>
public partial class ConfirmDialog : Control
{
	[Signal] public delegate void ConfirmedEventHandler();
	[Signal] public delegate void CancelledEventHandler();

	[Export] public string Title   { get; set; } = string.Empty;
	[Export] public string Message { get; set; } = string.Empty;

	public override void _Ready()
	{
		var titleLabel = GetNodeOrNull<Label>("%Title");
		if (titleLabel != null)
		{
			titleLabel.Text = Title;
			var font = FontManager.Instance?.GetFont(FontManager.FontType.LargeBlackOnLight);
			if (font != null) titleLabel.AddThemeFontOverride("font", font);
		}

		var messageLabel = GetNodeOrNull<Label>("%Message");
		if (messageLabel != null)
			messageLabel.Text = Message;

		var (normal, pressed, hover) = DialogButtonStyleBuilder.Build();
		foreach (var path in new[] { "%Yes", "%No" })
		{
			var btn = GetNodeOrNull<Button>(path);
			if (btn == null) continue;
			btn.AddThemeStyleboxOverride("normal",  normal);
			btn.AddThemeStyleboxOverride("pressed", pressed);
			btn.AddThemeStyleboxOverride("hover",   hover);
		}

		GetNode<Button>("%Yes").Pressed += OnYes;
		GetNode<Button>("%No").Pressed  += OnNo;
	}

	private void OnYes()
	{
		EmitSignal(SignalName.Confirmed);
		QueueFree();
	}

	private void OnNo()
	{
		EmitSignal(SignalName.Cancelled);
		QueueFree();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			OnNo();
	}
}
