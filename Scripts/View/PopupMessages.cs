using System;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Chooses the kinds of messages that only say so at the top of the city. Cancel changes nothing.</summary>
public partial class PopupMessages : Control
{
	private const int Texts = 310, FirstKind = 2, Margin = 16;

	public override void _Ready()
	{
		var settings = SettingsManager.Instance;
		var chosen   = settings.OnlyAtTop;
		GetNode<Label>("%Title").Text       = GameText.Get(Texts, 0, "Popup Messages");
		GetNode<Label>("%Explanation").Text = GameText.Get(Texts, 1, "Selected messages appear at top of screen only");
		var panel = GetNode<Control>("Panel"); // in some languages the explanation is longer
		panel.Size = new Vector2(Mathf.Max(panel.Size.X, GetNode<Label>("%Explanation").GetMinimumSize().X + Margin * 2), panel.Size.Y);
		foreach (var node in GetNode("%Kinds").GetChildren())
		{
			var button = (Button)node;
			var kind   = Enum.Parse<PopupKind>(button.Name);
			button.Text          = GameText.Get(Texts, FirstKind + button.GetIndex(), button.Text);
			button.ButtonPressed = chosen.HasFlag(kind);
			button.AddThemeStyleboxOverride("pressed", GetThemeStylebox("normal", "MenuPlaque")); // only the letters tell
			Mark(button);
			button.Toggled += isOn =>
			{
				chosen = isOn ? chosen | kind : chosen & ~kind;
				Mark(button);
			};
		}
		GetNode<Button>("%Ok").Text     = GameText.Get(Texts, 14, "Ok");
		GetNode<Button>("%Cancel").Text = GameText.Get(Texts, 15, "Cancel");
		GetNode<Button>("%Ok").Pressed += () =>
		{
			settings.OnlyAtTop = chosen;
			settings.SaveSettings();
			QueueFree();
		};
		GetNode<Button>("%Cancel").Pressed += QueueFree;
	}

	private void Mark(Button button)
	{
		if (button.ButtonPressed) button.AddThemeFontOverride("font", GetThemeFont("font", "YellowLabel"));
		else button.RemoveThemeFontOverride("font");
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
