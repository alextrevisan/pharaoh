using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What is over the pyramid beside the date: its left and right thirds turn the view, and the middle looks from the north again.</summary>
public partial class Compass : Control
{
	private const int Tips = 68, FirstTip = 44; // text section, and its line for the middle

	/// <summary>The pyramid with the mouse over each third, and while it is pressed there. The order is the middle, the left and the right.</summary>
	[Export] public Texture2D[] Hovered { get; set; }
	[Export] public Texture2D[] Held { get; set; }

	/// <summary>Quarters to the right that the view should turn, or null for the north.</summary>
	public event Action<int?> Asked;

	public override void _Ready()
	{
		var pyramid = GetParent<TextureRect>();
		var usual   = pyramid.Texture;
		SetUp("%North", 0, null, "Re-orient your view to Due North");
		SetUp("%Left", 1, -1, "Rotate the view clockwise");
		SetUp("%Right", 2, 1, "Rotate the view counter-clockwise");

		void SetUp(string path, int part, int? turns, string tip)
		{
			var button = GetNode<BaseButton>(path);
			button.TooltipText   = GameText.Get(Tips, FirstTip + part, tip);
			button.Pressed      += () => Asked?.Invoke(turns);
			button.MouseEntered += () => pyramid.Texture = Hovered[part];
			button.MouseExited  += () => pyramid.Texture = usual;
			button.ButtonDown   += () => pyramid.Texture = Held[part];
			button.ButtonUp     += () => pyramid.Texture = button.IsHovered() ? Hovered[part] : usual;
		}
	}
}
