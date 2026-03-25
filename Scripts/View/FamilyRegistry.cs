using Godot;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class FamilyRegistry : Control
{
	private const string PharaohUnloadedSg3 = "res://Pharaoh/Data/Pharaoh_Unloaded.sg3";
	private const int BackgroundIndex = 653;
	
	private TextureRect _background;
	
	public override void _Ready()
	{
		_background = GetNodeOrNull<TextureRect>("%Background");
		var bgTexture = SGImageLoader.LoadImage(PharaohUnloadedSg3, BackgroundIndex);
		
		if (bgTexture == null)
			return;
		
		_background.Texture = bgTexture;
		_background.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
		_background.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
		_background.TextureFilter = TextureFilterEnum.Linear;
	}
}
