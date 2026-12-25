using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Covers everything, menus and videos too, with the look of an old monitor, if the player wants it.</summary>
public partial class CrtScreen : CanvasLayer
{
	// Its layer is right above the one where Godot draws the menus, which is 1024.

	public override void _Ready()
	{
		Update();
		SettingsManager.Instance.SettingsChanged += Update;
	}

	public override void _ExitTree() => SettingsManager.Instance.SettingsChanged -= Update;

	private void Update()
	{
		Visible = SettingsManager.Instance.UseCrt;
		((ShaderMaterial)GetNode<ColorRect>("%Glass").Material).SetShaderParameter("saturation", SettingsManager.Instance.CrtColor / 100f);
	}
}
