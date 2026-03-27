using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private const string PharaohUnloadedSg3 = "res://Data/Pharaoh_Unloaded.sg3";
	private const int BackgroundIndex = 653;

	private TextureRect _background;
	private Panel _panel;

	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("%Background");
		_panel = GetNodeOrNull<Panel>("%FamilyRegistryPanel");

		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		if (bgTexture != null)
		{
			_background.Texture = bgTexture;
			_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
			_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
			_background.TextureFilter = TextureFilterEnum.Linear;
		}

		if (_panel != null)
			_panel.AddThemeStyleboxOverride("panel", PanelStyleBuilder.Build());
		
		var familyRegistryLabel = GetNode<Label>("%FamilyRegistry");
		familyRegistryLabel.AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnLight));
	}
}
