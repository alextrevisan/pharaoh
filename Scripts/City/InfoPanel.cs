using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What there is in a cell of the city. The right button or the check mark closes it.</summary>
public partial class InfoPanel : Control
{
	public override void _Ready() => GetNode<BaseButton>("%Close").Pressed += QueueFree;

	public void Open(Report report)
	{
		GetNode<Label>("%Title").Text = Text(report.Title);
		var text = GetNode<Label>("%Text");
		text.Text    = report.Text is { } line ? Text(line) : string.Empty;
		text.Visible = text.Text != string.Empty;

		var inset = GetNode<Control>("%Inset");
		inset.Visible = report.Inset.Count > 0;
		// Over land, the inset is large, with the text below.
		if (report.IsLand) inset.GetParent().MoveChild(text, inset.GetIndex());
		var model = GetNode<Label>("%Line");
		foreach (var parts in report.Inset.Select(row => row.Parts))
		{
			var label = (Label)model.Duplicate();
			label.Text    = string.Join(" ", parts.Select(part => part is GameTextLine words ? Text(words) : part.ToString()));
			label.Visible = true;
			if (report.IsLand) (label.HorizontalAlignment, label.SizeFlagsVertical) = (HorizontalAlignment.Center, SizeFlags.ExpandFill);
			model.GetParent().AddChild(label);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	private static string Text(GameTextLine line) => GameText.Get(line.Section, line.Line, string.Empty).Trim();
}
