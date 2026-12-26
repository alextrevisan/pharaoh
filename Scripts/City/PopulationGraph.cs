using System.Collections.Generic;
using System.Linq;
using Godot;

namespace pharaoh.Scripts.City;

/// <summary>Bars side by side, as tall as their values. The scale is the closest one where the tallest of them fits.</summary>
public partial class PopulationGraph : Control
{
	private const int SmallestTop = 100, Scales = 10;

	/// <summary>Pictures of a bar, from the widest one. A graph without them has plain bars.</summary>
	[Export] public Texture2D[] Bars { get; set; } = [];
	[Export] public Color Plain { get; set; } = Colors.Red;
	/// <summary>Width of a plain bar when there is room for it. It leaves a gap to the next one.</summary>
	[Export] public int PlainWidth { get; set; } = 4;

	private IReadOnlyList<int> _values = [];

	/// <summary>The value that reaches the top.</summary>
	public int Top { get; private set; } = SmallestTop;

	public void Show(IReadOnlyList<int> values)
	{
		_values = values;
		int most = values.DefaultIfEmpty().Max();
		Top = SmallestTop;
		for (int i = 1; i < Scales && most > Top; i++) Top *= 2;
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_values.Count == 0) return;
		float place = Size.X / _values.Count;
		var picture = Bars.FirstOrDefault(bar => bar.GetWidth() <= place);
		for (int i = 0; i < _values.Count; i++)
		{
			float height = Mathf.Min(Size.Y, Mathf.Floor(_values[i] * Size.Y / Top));
			if (height <= 0) continue;
			var at = new Vector2(i * place, Size.Y - height);
			if (picture != null) DrawTextureRectRegion(picture, new Rect2(at, picture.GetWidth(), height), new Rect2(0, 0, picture.GetWidth(), height));
			else DrawRect(new Rect2(at, place > PlainWidth ? PlainWidth : 1, height), Plain);
		}
	}
}
