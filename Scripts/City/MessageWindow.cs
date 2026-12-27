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
	private const int FirstPicture = 294, FirstDrawing = 657; // in Pharaoh_Unloaded
	private static readonly Rect2 DrawnArea = new(0, 28, 480, 448);
	private const int AnswerTexts = 44;
	private const int SiteTexts = 12, ComplianceTexts = 12, Units = 8, Month = 4;
	private const int Politics = 63, ToWhom = 5; // the line that says who the message is for
	private const int Help = 0, About = 1, News = 2; // kinds of window

	private const int BackTexts = 12, Block = 16, PictureSpace = 113;

	/// <summary>What the window shows. The links open others over it, and the player can come back.</summary>
	private record Page(int Number, string Title, string Caption, string Marked, CampaignParser.MmLayout Layout);
	private readonly Stack<Page> _before = new();
	private Page _page;
	private bool _hasDate, _hasSite, _hasRequest;
	private bool _mustAnswer;

	private static Dictionary<int, CampaignParser.MmBriefing> _messages; // in the current language
	static MessageWindow() => Language.Changed += () => _messages = null;
	private static Dictionary<int, CampaignParser.MmBriefing> Messages => _messages ??= CampaignParser.ParseMmFile(PharaohFiles.Briefings);
	internal static void Prepare() => _ = Messages;

	public static MessageWindow Open(Node parent, int number)
	{
		var window = GD.Load<PackedScene>("res://Ui/message_window.tscn").Instantiate<MessageWindow>();
		parent.AddChild(window);
		window.Show(PageOf(number));
		return window;
	}

	private static Page PageOf(int number) => Messages.GetValueOrDefault(number) is { } message
		? new Page(number, message.Title, message.Caption, message.Marked, message.Layout)
		: new Page(number, string.Empty, string.Empty, string.Empty, new CampaignParser.MmLayout(0, 0, 0, 0, 0));

	private void Show(Page page)
	{
		_page = page;
		var layout = page.Layout;
		var title  = GetNode<Label>("%Title");
		title.Text = page.Title;
		bool hasPicture = layout.Window == Help && layout.Picture > 0;
		GetNode<TextureRect>("%Picture").Texture = hasPicture ? PictureOf(layout.Picture) : null;
		title.CustomMinimumSize = new Vector2(0, hasPicture ? PictureSpace : 0);
		var caption = GetNode<Label>("%Caption");
		(caption.Text, caption.Visible) = (page.Caption, layout.Window == About);
		if (layout.Width > 0)
		{
			var panel = GetNode<Control>("%Panel");
			var area  = layout.Drawing > 0 ? DrawnArea : new Rect2(0, layout.Top, layout.Width * Block, layout.Height * Block);
			(panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) = (area.Position.X, area.Position.Y, area.End.X, area.End.Y);
		}
		bool isDrawn = layout.Drawing > 0;
		GetNode<TextureRect>("%Drawing").Texture  = isDrawn ? GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{FirstDrawing + layout.Drawing}.png") : null;
		GetNode<CanvasItem>("%Drawing").Visible   = isDrawn;
		// The drawing takes the place of the title, which goes under the text.
		title.Visible = !isDrawn;
		GetNode<Label>("%Subject").Text = isDrawn ? page.Title : string.Empty;
		Write(page.Marked);

		bool isFirst = _before.Count == 0;
		GetNode<CanvasItem>("%When").Visible = isFirst && _hasDate;
		GetNode<CanvasItem>("%Site").Visible = isFirst && _hasSite;
		GetNode<CanvasItem>("%Back").Visible = !isFirst;
		ShowRequest(isFirst && _hasRequest);
		int? overseer = isFirst && layout.Window == News && !_mustAnswer ? HelpTopics.OverseerOf(page.Number) : null;
		var shortcut = GetNode<TextureButton>("%Overseer");
		shortcut.Visible = overseer != null;
		if (overseer is { } who)
			(shortcut.TextureNormal, shortcut.TextureHover, shortcut.TexturePressed) = (OverseerNote.IconOf(who, 0), OverseerNote.IconOf(who, 1), OverseerNote.IconOf(who, 2));
		GetNode<CanvasItem>("%Help").Visible = isFirst && layout.Window == News && overseer == null && !_mustAnswer;
	}

	/// <summary>The player wants to see the overseer that the message is about.</summary>
	public event Action<int> OverseerAsked;

	/// <summary>Opens the message of a link in the place of this one.</summary>
	private void Follow(int number)
	{
		if (!Messages.ContainsKey(number)) return;
		_before.Push(_page);
		Show(PageOf(number));
	}

	/// <summary>Opens again a message that came before.</summary>
	public static MessageWindow Open(Node parent, StoredMessage message, SavedCity city)
	{
		string date = $"{GameText.Get(25, message.Month, string.Empty)}  {ScenarioText.Year(message.Year)}";
		if (message.HasPhrases)
		{
			var news = EventTexts.NewsOf(message, city);
			return OpenNews(parent, message.Number, EventTexts.TitleOf(news), date, EventTexts.TextOf(news), GiftAnswer.None, null);
		}
		var window = Open(parent, message.Number);
		if (KindOf(message.Number) != TextKind.Lesson)
			window.ShowEvent(date, message.Building > 0 && !MessageLog.TellsReady(message.Number) ? GameText.Get(28, message.Building, string.Empty) : string.Empty);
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
	public static MessageWindow OpenNews(Node parent, int number, string title, string date, string text, GiftAnswer answers, Action<GiftAnswer> onAnswer)
	{
		var window = GD.Load<PackedScene>("res://Ui/message_window.tscn").Instantiate<MessageWindow>();
		parent.AddChild(window);
		window._mustAnswer = answers != GiftAnswer.None;
		window.Show(PageOf(number) with { Title = title, Marked = text });
		window.ShowEvent(date, string.Empty);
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
		return window;
	}

	/// <summary>Whether the message tells of something in a place of the city, where the player can go.</summary>
	public static bool IsAboutPlace(int number) => KindOf(number) is TextKind.Trouble or TextKind.Attack;

	/// <summary>Offers to go to where it happened. The place is looked for only then, because armies move.</summary>
	public void OfferSite(Func<Vector2I?> find, Action<Vector2I> onGo)
	{
		var text = GetNode<Label>("%GoText");
		text.Text = GameText.Get(SiteTexts, 1, text.Text);
		GetNode<CanvasItem>("%Site").Visible = _hasSite = true;
		GetNode<BaseButton>("%Go").Pressed += () =>
		{
			QueueFree();
			if (find() is { } cell) onGo(cell);
		};
	}

	/// <summary>Says how much a request asks for, with a button to send it.</summary>
	public void OfferToSend(ScenarioEvent request, Action onSend)
	{
		string months = GameText.Get(Units, request.MonthsLeft == 1 ? Month : Month + 1, "Months").Trim();
		GetNode<TextureRect>("%AskedIcon").Texture = CommerceReport.IconOf(request.Item);
		GetNode<Label>("%AskedText").Text = $"{EventTexts.AmountOf(request.Item, request.Amount)} {CommerceReport.NameOf(request.Item)}";
		GetNode<Label>("%AskedTime").Text = $"{request.MonthsLeft} {months} {GameText.Get(ComplianceTexts, 2, "to comply").Trim()}";
		GetNode<BaseButton>("%Send").Pressed += () =>
		{
			QueueFree();
			onSend();
		};
		_hasRequest = true;
		ShowRequest(true);
	}

	private void ShowRequest(bool isShown)
	{
		GetNode<CanvasItem>("%Asked").Visible   = isShown;
		GetNode<CanvasItem>("%Send").Visible    = isShown;
		GetNode<CanvasItem>("%Subject").Visible = !isShown; // the button goes in its place
	}

	/// <summary>Tells when and where it happened. The news without a window of their own take the smaller one, and lessons and help have no date.</summary>
	public void ShowEvent(string date, string place)
	{
		if (place == string.Empty) place = $"{GameText.Get(Politics, ToWhom, "To")} {FamilyHome.FamilyName}";
		var when = GetNode<Label>("%When");
		if (_page.Layout is { Width: > 0, Window: not News }) return;
		(when.Text, when.Visible, _hasDate) = ($"{date}          {place}", true, true);
		if (_page.Layout.Width > 0) return;
		var panel = GetNode<Control>("%Panel");
		var small = GetNode<Control>("%EventArea");
		(panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) =
			(small.OffsetLeft, small.OffsetTop, small.OffsetRight, small.OffsetBottom);
	}

	public override void _Ready()
	{
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GetNode<BaseButton>("%Help").Pressed  += () => Follow(HelpTopics.Contents);
		GetNode<BaseButton>("%Overseer").Pressed += () =>
		{
			QueueFree();
			if (HelpTopics.OverseerOf(_page.Number) is { } overseer) OverseerAsked?.Invoke(overseer);
		};
		GetNode<BaseButton>("%Back").Pressed  += () => Show(_before.Pop());
		var back = GetNode<Label>("%BackText");
		back.Text = GameText.Get(BackTexts, 0, back.Text);
		GetNode<RichTextLabel>("%Text").MetaClicked += link => Follow(link.AsInt32());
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
	/// a number links the words that follow, joined by &, to another message.
	/// </summary>
	private void Write(string marked)
	{
		var label = GetNode<RichTextLabel>("%Text");
		label.Clear();
		// Splitting by a pattern with a group also gives what the group caught, in the odd places.
		string[] parts = Regex.Split(marked.Replace("\n", string.Empty), @"@G(\d+)");
		for (int i = 0; i < parts.Length; i++)
			if (i % 2 == 0) WriteLinks(label, WithoutMarks(parts[i]));
			else
			{
				label.PushParagraph(HorizontalAlignment.Center);
				label.AddImage(PictureOf(int.Parse(parts[i])));
				label.Pop();
				label.AddText("\n");
			}
	}

	private void WriteLinks(RichTextLabel label, string text)
	{
		int from = 0;
		foreach (Match link in Regex.Matches(text, @"@(\d+)([^\s,.;:]*)"))
		{
			label.AddText(text[from..link.Index]);
			label.PushMeta(int.Parse(link.Groups[1].Value), RichTextLabel.MetaUnderline.Never);
			label.PushFont(GetThemeFont("font", "BlueLabel"));
			label.AddText(link.Groups[2].Value.Replace('&', ' '));
			label.Pop();
			label.Pop();
			from = link.Index + link.Length;
		}
		label.AddText(text[from..]);
	}

	private static Texture2D PictureOf(int number) => GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{FirstPicture + number}.png");

	/// <summary>The links keep theirs.</summary>
	private static string WithoutMarks(string marked)
	{
		string text = marked.Replace("@L", "\n").Replace("@P", "\n        ");
		// The marks often come together, but the text never has more than one blank line.
		return Regex.Replace(string.Join("\n", text.Split('\n').Select(line => line.TrimEnd())), "\n{3,}", "\n\n").Trim('\n');
	}
}
