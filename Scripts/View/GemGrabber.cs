using Godot;

namespace pharaoh.Scripts.View;

/// <summary>
/// The grabber of the scroll bars in the theme. Godot stretches it to show how much of the content is in view, but the
/// gem of the original has always the same size, and goes from one end of the bar to the other.
/// </summary>
[Tool, GlobalClass]
public partial class GemGrabber : StyleBox
{
	private Texture2D _gem;

	[Export]
	public Texture2D Gem
	{
		get => _gem;
		set
		{
			_gem = value;
			EmitChanged();
		}
	}

	public override void _Draw(Rid canvasItem, Rect2 rect)
	{
		if (Gem == null) return;

		var size   = Gem.GetSize();
		var center = rect.GetCenter();
		if (GetCurrentItemDrawn() is ScrollBar bar)
		{
			double range = bar.MaxValue - bar.MinValue - bar.Page;
			float  part  = range > 0 ? (float)Mathf.Clamp((bar.Value - bar.MinValue) / range, 0, 1) : 0;
			int    along = bar is VScrollBar ? 1 : 0;
			float  first = bar.GetThemeIcon("decrement").GetSize()[along];
			float  last  = bar.Size[along] - bar.GetThemeIcon("increment").GetSize()[along] - size[along];
			center[along] = Mathf.Lerp(first, Mathf.Max(first, last), part) + size[along] / 2;
		}
		Gem.Draw(canvasItem, (center - size / 2).Ceil());
	}
}
