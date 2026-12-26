using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>What the messages of the file are about: something in particular in the city, how to play, or anything else.</summary>
public enum TextKind { Usual, Trouble, Attack, Lesson }

/// <summary>
/// A message of Pharaoh_MM.txt. Lessons take the whole screen, and news of the city a window over the map. The right
/// button or the check mark closes it.
/// </summary>
public partial class MessageWindow : Control
{
	private const int FirstPicture = 294; // in Pharaoh_Unloaded
	private const int AnswerTexts = 44;
	private const int SiteTexts = 12;

	private string _marked = string.Empty;
	private bool _mustAnswer;

	private static Dictionary<int, CampaignParser.MmBriefing> _messages;
	private static Dictionary<int, CampaignParser.MmBriefing> Messages => _messages ??= CampaignParser.ParseMmFile(PharaohFiles.Briefings);

	public static MessageWindow Open(Node parent, int number)
	{
		var window  = GD.Load<PackedScene>("res://Ui/message_window.tscn").Instantiate<MessageWindow>();
		var message = Messages.GetValueOrDefault(number);
		window.GetNode<Label>("%Title").Text = message?.Title ?? string.Empty;
		window._marked = message?.Marked ?? string.Empty;
		window.Write(window._marked);
		parent.AddChild(window);
		return window;
	}

	/// <summary>Opens again a message that came before.</summary>
	public static MessageWindow Open(Node parent, StoredMessage message, SavedCity city)
	{
		string date = $"{GameText.Get(25, message.Month, string.Empty)}  {ScenarioText.Year(message.Year)}";
		if (message.HasPhrases)
		{
			var news = EventTexts.NewsOf(message, city);
			return OpenNews(parent, EventTexts.TitleOf(news), date, EventTexts.TextOf(news), GiftAnswer.None, null);
		}
		var window = Open(parent, message.Number);
		if (KindOf(message.Number) != TextKind.Lesson)
			window.ShowEvent(date, message.Building > 0 ? GameText.Get(28, message.Building, string.Empty) : string.Empty);
		return window;
	}

	public static string TitleOf(StoredMessage message, SavedCity city) =>
		message.HasPhrases ? EventTexts.TitleOf(EventTexts.NewsOf(message, city)) : Messages.GetValueOrDefault(message.Number)?.Title ?? string.Empty;

	public static TextKind KindOf(int number) => (Messages.GetValueOrDefault(number)?.Kind ?? 0) switch
	{
		1 => TextKind.Trouble,
		7 => TextKind.Attack,
		4 => TextKind.Lesson,
		_ => TextKind.Usual,
	};

	/// <summary>Shows the news of an event. Those that offer something only close with an answer.</summary>
	public static MessageWindow OpenNews(Node parent, string title, string date, string text, GiftAnswer answers, Action<GiftAnswer> onAnswer)
	{
		var window = GD.Load<PackedScene>("res://Ui/message_window.tscn").Instantiate<MessageWindow>();
		window.GetNode<Label>("%Title").Text = title;
		window._marked = text;
		window.ShowEvent(date, string.Empty);
		window._mustAnswer = answers != GiftAnswer.None;
		window.GetNode<CanvasItem>("%Close").Visible = !window._mustAnswer;
		var choices = new[] { ("%Accept", GiftAnswer.Accept, 207), ("%Refuse", GiftAnswer.Refuse, 208), ("%Postpone", GiftAnswer.Postpone, 209) };
		foreach (var (path, answer, line) in choices)
		{
			var button = window.GetNode<Button>(path);
			button.Text     = GameText.Get(AnswerTexts, line, button.Text);
			button.Visible  = answers.HasFlag(answer);
			button.Pressed += () =>
			{
				window.QueueFree();
				onAnswer(answer);
			};
		}
		parent.AddChild(window);
		return window;
	}

	/// <summary>Whether the message tells of something in a place of the city, where the player can go.</summary>
	public static bool IsAboutPlace(int number) => KindOf(number) is TextKind.Trouble or TextKind.Attack;

	/// <summary>Offers to go to where it happened. The place is looked for only then, because armies move.</summary>
	public void OfferSite(Func<Vector2I?> find, Action<Vector2I> onGo)
	{
		var text = GetNode<Label>("%GoText");
		text.Text = GameText.Get(SiteTexts, 1, text.Text);
		GetNode<CanvasItem>("%Site").Visible = true;
		GetNode<BaseButton>("%Go").Pressed += () =>
		{
			QueueFree();
			if (find() is { } cell) onGo(cell);
		};
	}

	/// <summary>Changes to the smaller window, with when and where it happened.</summary>
	public void ShowEvent(string date, string place)
	{
		var when = GetNode<Label>("%When");
		(when.Text, when.Visible) = ($"{date}          {place}", true);
		Write(_marked);
		var panel = GetNode<Control>("%Panel");
		var small = GetNode<Control>("%EventArea");
		(panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) =
			(small.OffsetLeft, small.OffsetTop, small.OffsetRight, small.OffsetBottom);
	}

	public override void _Ready()
	{
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GemScrollBar.Cover(GetNode<RichTextLabel>("%Text").GetVScrollBar());
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		if (_mustAnswer) return;
		QueueFree();
	}

	/// <summary>
	/// Shows a text with the marks of the file: @L breaks the line, @P starts a paragraph, @G is a picture and @ with
	/// only a number links to another message, which is not done yet.
	/// </summary>
	private void Write(string marked)
	{
		var label = GetNode<RichTextLabel>("%Text");
		label.Clear();
		// Splitting by a pattern with a group also gives what the group caught, in the odd places.
		string[] parts = Regex.Split(marked.Replace("\n", string.Empty), @"@G(\d+)");
		for (int i = 0; i < parts.Length; i++)
			if (i % 2 == 0) label.AddText(WithoutMarks(parts[i]));
			else
			{
				label.PushParagraph(HorizontalAlignment.Center);
				label.AddImage(GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{FirstPicture + int.Parse(parts[i])}.png"));
				label.Pop();
				label.AddText("\n");
			}
	}

	private static string WithoutMarks(string marked)
	{
		string text = Regex.Replace(marked, @"@\d+([^\s,.;:]*)", match => match.Groups[1].Value.Replace('&', ' '));
		text = text.Replace("@L", "\n").Replace("@P", "\n        ");
		// The marks often come together, but the text never has more than one blank line.
		return Regex.Replace(string.Join("\n", text.Split('\n').Select(line => line.TrimEnd())), "\n{3,}", "\n\n").Trim('\n');
	}
}
