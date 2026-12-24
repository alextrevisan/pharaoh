#if TOOLS
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using Pharaoh.Core.Vfs;
using pharaoh.Scripts.Core;

namespace Pharaoh.VFS;

/// <summary>
/// Panel with the .sg3 files and their groups on the left and the thumbnails on the right.
/// Drag a thumbnail to a texture property; double-click copies the path.
/// </summary>
[Tool]
public partial class VFSBrowser : HSplitContainer
{
	private const int ThumbnailSize = 64;
	private const int ThumbnailsPerFrame = 24;

	private Tree _tree;
	private VFSThumbnailList _thumbnails;
	private readonly Queue<VfsPath> _pending = new();

	public override void _Ready()
	{
		if (GameFolder.Root == null)
		{
			AddFolderButton();
			return;
		}

		_tree = new Tree { HideRoot = true, CustomMinimumSize = new Vector2(220, 180) };
		_tree.ItemSelected += OnTreeItemSelected;
		_tree.ItemCollapsed += OnTreeItemToggled;
		AddChild(_tree);

		_thumbnails = new VFSThumbnailList
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MaxColumns = 0,
			IconMode = ItemList.IconModeEnum.Top,
			FixedColumnWidth = ThumbnailSize + 24,
			FixedIconSize = new Vector2I(ThumbnailSize, ThumbnailSize),
		};
		_thumbnails.ItemActivated += index =>
			DisplayServer.ClipboardSet(_thumbnails.GetItemMetadata((int)index).AsString());
		AddChild(_thumbnails);

		PopulateArchives();
	}

	public override void _Process(double delta)
	{
		// Little by little, so files with thousands of images do not freeze the editor.
		for (int i = 0; i < ThumbnailsPerFrame && _pending.TryDequeue(out var path); i++)
		{
			string address = path.ToString();
			int item = _thumbnails.AddItem(path.Index.ToString(), ResourceLoader.Load<Texture2D>(address));
			_thumbnails.SetItemMetadata(item, address);
			_thumbnails.SetItemTooltip(item, address);
		}
	}

	private void AddFolderButton()
	{
		var dialog = new FileDialog
		{
			Title = "Pharaoh install folder",
			FileMode = FileDialog.FileModeEnum.OpenDir,
			Access = FileDialog.AccessEnum.Filesystem,
			UseNativeDialog = true,
		};
		var button = new Button { Text = "Choose the Pharaoh folder (saves and restarts the editor)" };
		button.Pressed += () => dialog.PopupCentered(new Vector2I(800, 560));
		dialog.DirSelected += directory =>
		{
			// Restarts because the open scenes have already loaded placeholder textures instead of the images.
			if (GameFolder.TrySet(directory)) EditorInterface.Singleton.RestartEditor(true);
			else button.Text = "Pharaoh is not in this folder. Choose another";
		};
		AddChild(button);
		AddChild(dialog);
	}

	private void PopulateArchives()
	{
		var root = _tree.CreateItem();
		foreach (string file in GameFiles.List(GameFolder.Resolve("Data"), ".sg3"))
		{
			var item = _tree.CreateItem(root);
			item.SetText(0, Path.GetFileName(file));
			item.SetMetadata(0, file);

			// Placeholder child: the groups are only read when expanded.
			_tree.CreateItem(item);
			item.Collapsed = true;
		}
	}

	private void OnTreeItemToggled(TreeItem item)
	{
		if (item.Collapsed || item.GetParent() != _tree.GetRoot()) return;
		if (item.GetFirstChild() is not { } first || first.GetText(0).Length > 0) return;

		first.Free();
		var sg = SGFile.FromPath(item.GetMetadata(0).AsString());
		foreach (string folder in ListImages(sg).Select(sg.GetFolder).Where(f => f != null).Distinct())
			_tree.CreateItem(item).SetText(0, folder);
	}

	private void OnTreeItemSelected()
	{
		_pending.Clear();
		_thumbnails.Clear();

		var item = _tree.GetSelected();
		bool isArchive = item.GetParent() == _tree.GetRoot();
		string file = (isArchive ? item : item.GetParent()).GetMetadata(0).AsString();
		if (file.Length == 0) return;

		var sg = SGFile.FromPath(file);
		foreach (int index in ListImages(sg))
		{
			string folder = sg.GetFolder(index);
			if (isArchive || folder == item.GetText(0))
				_pending.Enqueue(new VfsPath(Path.GetFileNameWithoutExtension(file), folder, index));
		}
	}

	private static IEnumerable<int> ListImages(SGFile sg) =>
		Enumerable.Range(0, sg.Images.Length)
			.Where(i => sg.Images[i] is { Width: > 0, Height: > 0, Length: > 0 });
}
#endif
