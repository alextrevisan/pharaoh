using Godot;
using System;
using System.IO;
using System.Linq;
using Pharaoh.VFS.Core;
using Pharaoh.VFS.Core.Formats;

namespace Pharaoh.VFS;

[Tool]
public partial class VFSPlugin : EditorPlugin
{
	private VFSRuntime _vfsRuntime = null!;
	private VFSResourceLoader _resourceLoader = null!;
	private Button _vfsButton = null!;

	public override void _EnterTree()
	{
		GD.Print("[VFS Plugin] Entering tree...");

		// Create VFS Runtime (lazy init)
		_vfsRuntime = new VFSRuntime();
		var tree = Engine.GetMainLoop() as SceneTree;
		tree?.Root.AddChild(_vfsRuntime);

		// Register custom resource loader for vfs:// paths
		_resourceLoader = new VFSResourceLoader();
		_resourceLoader.SetVFSRuntime(_vfsRuntime);
		ResourceLoader.AddResourceFormatLoader(_resourceLoader, true);
		GD.Print("[VFS Plugin] ResourceFormatLoader registered");

		// Add VFS button to the bottom of the filesystem dock
		AddVFSButton();

		GD.Print("[VFS Plugin] Editor plugin loaded (lazy init enabled)");
		GD.Print("[VFS Plugin] Usage: VFSRuntime.Instance.LoadTexture(\"vfs://expansion/005\")");
	}

	private void AddVFSButton()
	{
		var fsDock = GetEditorInterface().GetFileSystemDock();

		if (fsDock != null)
		{
			// Create a panel to hold the button at the bottom of the dock
			var panel = new PanelContainer();
			panel.Name = "VFSButtonPanel";
			
			var vbox = new VBoxContainer();
			panel.AddChild(vbox);
			
			var separator = new HSeparator();
			vbox.AddChild(separator);
			
			_vfsButton = new Button();
			_vfsButton.Text = "📂 Open VFS Selector";
			_vfsButton.IconAlignment = HorizontalAlignment.Left;
			_vfsButton.Alignment = HorizontalAlignment.Center;
			_vfsButton.TooltipText = "Click to browse and select VFS textures (vfs:// paths)";
			_vfsButton.Pressed += OnVFSButtonPressed;
			
			var margin = new MarginContainer();
			margin.AddThemeConstantOverride("margin_left", 10);
			margin.AddThemeConstantOverride("margin_right", 10);
			margin.AddThemeConstantOverride("margin_top", 5);
			margin.AddThemeConstantOverride("margin_bottom", 5);
			margin.AddChild(_vfsButton);
			
			vbox.AddChild(margin);
			
			fsDock.AddChild(panel);

			GD.Print("[VFS Plugin] VFS button added to FileSystem dock");
		}
	}

	private void OnVFSButtonPressed()
	{
		// Show VFS selector dialog
		var dialog = new VFSSelectorDialog();
		dialog.SetVFSRuntime(_vfsRuntime);
		dialog.SetOnConfirmed((path) =>
		{
			GD.Print($"[VFS] Confirmed selection: {path}");
			DisplayServer.ClipboardSet(path);
			GD.Print($"[VFS] Path copied to clipboard: {path}");
		});

		var tree = Engine.GetMainLoop() as SceneTree;
		tree?.Root.AddChild(dialog);
		dialog.PopupCentered(new Vector2I(700, 550));
	}

	public override void _ExitTree()
	{
		GD.Print("[VFS Plugin] Exiting tree...");

		if (_resourceLoader != null)
		{
			ResourceLoader.RemoveResourceFormatLoader(_resourceLoader);
		}

		if (_vfsRuntime != null)
		{
			_vfsRuntime.ClearCache();
			_vfsRuntime.QueueFree();
		}

		GD.Print("[VFS Plugin] Editor plugin unloaded");
	}
}
