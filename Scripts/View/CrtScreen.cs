using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Covers everything with the look of an old monitor, if the player wants it for the game, for the videos or for both.</summary>
public partial class CrtScreen : CanvasLayer
{
	// Its layer is right above the one where Godot draws the menus, which is 1024.

	public override void _Ready()
	{
		Update();
		SettingsManager.Instance.SettingsChanged += Update;
		VideoScreen.Changed += Update;
	}

	public override void _ExitTree()
	{
		SettingsManager.Instance.SettingsChanged -= Update;
		VideoScreen.Changed -= Update;
	}

	private void Update()
	{
		Visible = VideoScreen.IsOpen ? SettingsManager.Instance.UseCrtInVideos : SettingsManager.Instance.UseCrt;
		((ShaderMaterial)GetNode<ColorRect>("%Glass").Material).SetShaderParameter("saturation", SettingsManager.Instance.CrtColor / 100f);
	}
}
