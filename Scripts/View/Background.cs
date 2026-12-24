using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Background image that follows the debanding option.</summary>
public partial class Background : TextureRect
{
	private Material _debanding;

	public override void _Ready()
	{
		_debanding = GD.Load<Material>("res://shaders/debanding_shader.material");
		UpdateDebanding();
		SettingsManager.Instance.SettingsChanged += UpdateDebanding;
	}

	public override void _ExitTree() => SettingsManager.Instance.SettingsChanged -= UpdateDebanding;

	private void UpdateDebanding() => Material = SettingsManager.Instance.UseDebanding ? _debanding : null;
}
