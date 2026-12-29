using Godot;

namespace pharaoh.Scripts.Core;

public static class NodeTexts
{
	/// <summary>Writes the text in the label at the path.</summary>
	public static void Write(this Node node, string path, string text) => node.GetNode<Label>(path).Text = text;
}
