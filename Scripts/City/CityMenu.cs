using Godot;

namespace pharaoh.Scripts.City;

/// <summary>
/// Top bar menu. The item under the mouse uses the font of the theme's YellowLabel variation; PopupMenu can
/// only change the color, and here the color is part of the font.
/// </summary>
public partial class CityMenu : PopupMenu
{
	private readonly Label _hovered = new()
	{
		ThemeTypeVariation = "YellowLabel", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false,
	};

	public override void _Ready()
	{
		AddThemeColorOverride("font_hover_color", Colors.Transparent);
		AddChild(_hovered);
	}

	public override void _Process(double delta)
	{
		int item = Visible ? GetFocusedItem() : -1;
		_hovered.Visible = item >= 0;
		if (item < 0) return;

		var panel = GetThemeStylebox("panel");
		float row = (Size.Y - panel.GetMinimumSize().Y) / ItemCount;
		_hovered.Text     = GetItemText(item);
		_hovered.Position = panel.GetOffset() + new Vector2(0, item * row);
	}
}
