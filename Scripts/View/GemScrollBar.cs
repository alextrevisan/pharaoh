using Godot;

namespace pharaoh.Scripts.View;

/// <summary>
/// The scroll bar of the original, whose gem has always the same size. Godot stretches it to show how much of the
/// text is in view, so this one goes over the bar of the control and moves it.
/// </summary>
public partial class GemScrollBar : VScrollBar
{
	private ScrollBar _covered;

	/// <summary>Covers the bar inside a RichTextLabel or a ScrollContainer.</summary>
	public static void Cover(VScrollBar bar)
	{
		var gem = new GemScrollBar { _covered = bar, Page = 0, Step = 1 };
		bar.SelfModulate = Colors.Transparent;
		bar.AddChild(gem);
		gem.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
	}

	public override void _Ready()
	{
		_covered.Changed      += Follow;
		_covered.ValueChanged += _ => Follow();
		ValueChanged          += value => _covered.Value = value;
		Follow();
	}

	private void Follow()
	{
		MaxValue = Mathf.Max(_covered.MinValue, _covered.MaxValue - _covered.Page);
		SetValueNoSignal(_covered.Value);
	}
}
