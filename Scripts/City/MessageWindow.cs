using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.City;

/// <summary>
/// A message of Pharaoh_MM.txt. Lessons take the whole screen, and news of the city a window over the map. The right
/// button or the check mark closes it.
/// </summary>
public partial class MessageWindow : Control
{
	private const int FirstPicture = 294; // in Pharaoh_Unloaded

	private string _marked = string.Empty;

	private static Dictionary<int, CampaignParser.MmBriefing> _messages;

	public static MessageWindow Open(Node parent, int number)
	{
		_messages ??= CampaignParser.ParseMmFile(PharaohFiles.Briefings);
		var window  = GD.Load<PackedScene>("res://Ui/message_window.tscn").Instantiate<MessageWindow>();
		var message = _messages.GetValueOrDefault(number);
		window.GetNode<Label>("%Title").Text = message?.Title ?? string.Empty;
		window._marked = message?.Marked ?? string.Empty;
		window.Write(window._marked);
		parent.AddChild(window);
		return window;
	}

	/// <summary>Changes to the smaller window, with when and where it happened.</summary>
	public void ShowEvent(string date, string place)
	{
		Write($"{date}          {place}@L@L{_marked}");
		var panel = GetNode<Control>("%Panel");
		var small = GetNode<Control>("%EventArea");
		(panel.OffsetLeft, panel.OffsetTop, panel.OffsetRight, panel.OffsetBottom) =
			(small.OffsetLeft, small.OffsetTop, small.OffsetRight, small.OffsetBottom);
	}

	public override void _Ready() => GetNode<BaseButton>("%Close").Pressed += QueueFree;

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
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
