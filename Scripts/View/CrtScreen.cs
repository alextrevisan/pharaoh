using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Covers everything, menus and videos too, with the look of an old monitor, if the player wants it.</summary>
public partial class CrtScreen : CanvasLayer
{
	// Its layer is right above the one where Godot draws the menus, which is 1024.
	private const float VideoCurvature = 0.04f;

	public static CrtScreen Instance { get; private set; }

	/// <summary>The glass bends only over videos: anywhere else the mouse would be off from what it points at.</summary>
	public bool ShowsVideo { set => ((ShaderMaterial)GetNode<ColorRect>("%Glass").Material).SetShaderParameter("curvature", value ? VideoCurvature : 0f); }

	public override void _Ready()
	{
		Instance = this;
		UpdateVisibility();
		SettingsManager.Instance.SettingsChanged += UpdateVisibility;
	}

	public override void _ExitTree() => SettingsManager.Instance.SettingsChanged -= UpdateVisibility;

	private void UpdateVisibility() => Visible = SettingsManager.Instance.UseCrt;
}
