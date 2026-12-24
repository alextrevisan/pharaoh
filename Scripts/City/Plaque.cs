using System.Linq;
using Godot;

namespace pharaoh.Scripts.City;

/// <summary>A line of text over the top of the city, with an ornament at each end. It comes in a few widths.</summary>
public partial class Plaque : Panel
{
	// Measured in the original: text up to 100, 200 and 300 pixels wide, and any other.
	private static readonly (int Text, int Width)[] Widths = [(100, 208), (200, 304), (300, 416)];
	private const int Widest = 464;

	[Export] public Texture2D Ornament { get; set; }

	/// <summary>Always of the largest size, with the ornaments however long the text is.</summary>
	[Export] public bool IsWide { get; set; }

	public string Text
	{
		get => GetNode<Label>("Text").Text;
		set
		{
			var label = GetNode<Label>("Text");
			label.Text = value;
			float length = label.GetThemeFont("font").GetStringSize(value, HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X;
			int width = IsWide ? Widest : Widths.Where(size => length <= size.Text).Select(size => size.Width).FirstOrDefault(Widest);
			CustomMinimumSize = new Vector2(width, CustomMinimumSize.Y);
			foreach (string end in new[] { "Left", "Right" })
			{
				GetNode<TextureRect>(end).Texture = Ornament;
				GetNode<TextureRect>(end).Visible = IsWide || width < Widest;
			}
		}
	}
}
