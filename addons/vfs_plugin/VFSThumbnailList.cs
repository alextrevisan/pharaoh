#if TOOLS
using Godot;

namespace Pharaoh.VFS;

/// <summary>List of thumbnails that can be dragged to the Inspector or to the scene.</summary>
[Tool]
public partial class VFSThumbnailList : ItemList
{
	public override Variant _GetDragData(Vector2 atPosition)
	{
		int item = GetItemAtPosition(atPosition, true);
		if (item < 0) return default;

		SetDragPreview(new TextureRect { Texture = GetItemIcon(item) });

		// Same format as Godot's FileSystem panel.
		return new Godot.Collections.Dictionary
		{
			["type"] = "files",
			["files"] = new[] { GetItemMetadata(item).AsString() },
			["from"] = this,
		};
	}
}
#endif
