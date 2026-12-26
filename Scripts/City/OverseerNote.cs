using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>More about something in the report of an overseer, which waits behind it in gray. The right button closes it.</summary>
public partial class OverseerNote : Control
{
	private const int FirstOverseer = 427; // in Pharaoh_General, three pictures for each button

	/// <summary>The player wants to see who knows more, or the help if nobody does.</summary>
	public event Action MoreAsked;

	/// <param name="report">What the note is about.</param>
	/// <param name="grayHeight">Of the part of the report that turns gray.</param>
	public static OverseerNote Open(Control report, string text, int grayHeight, int height)
	{
		var note = GD.Load<PackedScene>("res://Ui/overseer_note.tscn").Instantiate<OverseerNote>();
		report.AddChild(note);
		note.GetNode<Label>("%Text").Text     = text;
		note.GetNode<Label>("%Continue").Text = GameText.Get(13, 1, "Right-click to continue");
		var gray = note.GetNode<Control>("%Gray");
		gray.Size = new Vector2(gray.Size.X, grayHeight);
		var panel = note.GetNode<Control>("%Panel");
		panel.Size = new Vector2(panel.Size.X, height);
		note.GetNode<BaseButton>("%More").Pressed += () => note.MoreAsked?.Invoke();
		return note;
	}

	/// <summary>Offers a way to an overseer, or to the help if it is null.</summary>
	public void OfferMore(int? overseer)
	{
		var button = GetNode<TextureButton>("%More");
		button.Visible = true;
		if (overseer is not { } who) return;
		(button.TextureNormal, button.TextureHover, button.TexturePressed) = (IconOf(who, 0), IconOf(who, 1), IconOf(who, 2));
	}

	public static Texture2D IconOf(int overseer, int state) => GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{FirstOverseer + overseer * 3 + state}.png");

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
