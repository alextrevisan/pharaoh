using System;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The messages that came to the player: the left button reads one of them again, and the right one deletes it.</summary>
public partial class MessageList : Control
{
	private const int Texts = 63, Months = 25;
	// Each kind of message has an image for the unread ones, and the next for the others.
	private const int UsualIcon = 304, TroubleIcon = 306, LessonIcon = 308;

	private SavedCity _city;
	private Action<StoredMessage> _onOpen;

	public static MessageList Open(Node parent, SavedCity city, Action<StoredMessage> onOpen)
	{
		var list = GD.Load<PackedScene>("res://Ui/message_list.tscn").Instantiate<MessageList>();
		(list._city, list._onOpen) = (city, onOpen);
		parent.AddChild(list);
		return list;
	}

	public override void _Ready()
	{
		foreach (var (path, line) in new[] { ("%Title", 0), ("%None", 1), ("%DateHeader", 2), ("%SubjectHeader", 3), ("%Hint", 4) })
		{
			var label = GetNode<Label>(path);
			label.Text = GameText.Get(Texts, line, label.Text);
		}
		var delete = GetNode<Button>("%DeleteRead");
		delete.Text     = GameText.Get(Texts, 6, delete.Text);
		delete.Pressed += () =>
		{
			_city.Messages.DeleteRead(message => MessageWindow.KindOf(message.Number) == TextKind.Lesson);
			Fill();
		};
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GemScrollBar.Cover(GetNode<ScrollContainer>("%Scroll").GetVScrollBar());
		Fill();
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		AcceptEvent();
		QueueFree();
	}

	private void Fill()
	{
		var rows = GetNode<Container>("%Rows");
		foreach (var row in rows.GetChildren())
		{
			rows.RemoveChild(row);
			row.QueueFree();
		}
		var messages = _city.Messages.All;
		foreach (var message in messages) rows.AddChild(RowOf(message));
		bool any = messages.Count > 0;
		foreach (string path in new[] { "%DateHeader", "%SubjectHeader", "%Hint", "%DeleteRead", "%Scroll" }) GetNode<CanvasItem>(path).Visible = any;
		GetNode<CanvasItem>("%None").Visible = !any;
	}

	private Button RowOf(StoredMessage message)
	{
		var row = GD.Load<PackedScene>("res://Ui/message_row.tscn").Instantiate<Button>();
		row.GetNode<Label>("Month").Text   = GameText.Get(Months, message.Month, string.Empty);
		row.GetNode<Label>("Year").Text    = ScenarioText.Year(message.Year);
		row.GetNode<Label>("Subject").Text = MessageWindow.TitleOf(message, _city);
		ShowIcon();
		row.MouseEntered += () => Paint("YellowLabel");
		row.MouseExited  += () => Paint("WhiteLabel");
		row.GuiInput     += @event =>
		{
			if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right }) return;
			row.AcceptEvent();
			if (!@event.IsPressed()) return;
			_city.Messages.Delete(message);
			Fill();
		};
		row.Pressed += () =>
		{
			_onOpen(message);
			ShowIcon();
		};
		return row;

		void ShowIcon()
		{
			int icon = MessageWindow.KindOf(message.Number) switch
			{
				TextKind.Lesson  => LessonIcon,
				TextKind.Trouble => TroubleIcon,
				_                         => UsualIcon,
			};
			row.GetNode<TextureRect>("Icon").Texture = GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{icon + (message.IsRead ? 1 : 0)}.png");
		}

		void Paint(string style)
		{
			foreach (var part in new[] { "Month", "Year", "Subject" }) row.GetNode<Label>(part).ThemeTypeVariation = style;
		}
	}
}
