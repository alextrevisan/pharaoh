using Godot;

namespace pharaoh.Scripts.View;

/// <summary>The look of the list of an option button. The menus of the theme are those of the top bar, with no border and nothing beside the text.</summary>
public static class DropList
{
	public static void Dress(OptionButton button)
	{
		var list = button.GetPopup();
		list.AddThemeStyleboxOverride("panel", button.GetThemeStylebox("panel", "InsetPanel"));
		list.AddThemeFontOverride("font", button.GetThemeFont("font", "WhiteLabel"));
		list.AddThemeStyleboxOverride("hover", button.GetThemeStylebox("hover", "RowButton"));
		list.AddThemeConstantOverride("item_end_padding", -26);
		list.AddThemeConstantOverride("v_separation", 4);
		for (int i = 0; i < list.ItemCount; i++) list.SetItemAsRadioCheckable(i, false);
	}
}
