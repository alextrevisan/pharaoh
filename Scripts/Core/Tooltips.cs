using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>What tells something when the mouse rests over it: nothing, the map of the city, or everything.</summary>
public enum MouseHelp { Off, Some, Full }

/// <summary>Keeps the tooltips of Godot from showing when the player does not want them.</summary>
public static class Tooltips
{
	/// <summary>The controls in this group tell things also with some help only.</summary>
	public const string Essential = "essential_tooltips";

	private static readonly StringName Panel = "TooltipPanel"; // the variation of the theme that Godot gives them

	public static void Watch(SceneTree tree) => tree.NodeAdded += node =>
	{
		var help = SettingsManager.Instance.MouseHelp;
		if (help == MouseHelp.Full || node is not PopupPanel tip || tip.ThemeTypeVariation != Panel) return;
		if (help == MouseHelp.Some && tip.GetParent().IsInGroup(Essential)) return;
		// Godot is about to show it, and it is not drawn until this frame ends.
		Callable.From(() => { if (GodotObject.IsInstanceValid(tip)) tip.Hide(); }).CallDeferred();
	};
}
