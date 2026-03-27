using Godot;
using System;

namespace Pharaoh.VFS;

/// <summary>
/// Dialog for selecting VFS textures in the editor.
/// Opens when user clicks the VFS button in FileSystem dock.
/// </summary>
public partial class VFSSelectorDialog : Window
{
    private Tree _tree = null!;
    private TextureRect _preview = null!;
    private Label _statusLabel = null!;
    private Label _pathLabel = null!;
    private Button _selectButton = null!;
    private VFSRuntime _vfs = null!;
    private string _selectedPath = "";
    private Action<string>? _onConfirmed;

    public VFSSelectorDialog()
    {
        Title = "VFS Texture Selector";
        Size = new Vector2I(700, 550);
        Exclusive = false;
        Transient = true;
    }

    public void SetVFSRuntime(VFSRuntime vfs)
    {
        _vfs = vfs;
    }

    public void SetOnConfirmed(Action<string> callback)
    {
        _onConfirmed = callback;
    }

    public string GetSelectedPath()
    {
        return _selectedPath;
    }

    public override void _Ready()
    {
        var vbox = new VBoxContainer();
        AddChild(vbox);
        vbox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Header
        var header = new Label();
        header.Text = "VFS Texture Selector";
        header.AddThemeFontOverride("font", ThemeDB.FallbackFont);
        header.AddThemeFontSizeOverride("font_size", 18 * 3);
        vbox.AddChild(header);

        // Info label
        var infoLabel = new Label();
        infoLabel.Text = "Click an image to select. Path is copied to clipboard.";
        infoLabel.AddThemeColorOverride("font_color", Colors.Gray);
        vbox.AddChild(infoLabel);

        // Tree for browsing
        _tree = new Tree();
        _tree.HideRoot = true;
        _tree.ItemSelected += OnTreeItemSelected;
        _tree.SetVSizeFlags(Control.SizeFlags.ExpandFill);
        vbox.AddChild(_tree);

        // Preview section
        var hbox = new HBoxContainer();
        hbox.SetVSizeFlags(Control.SizeFlags.ExpandFill);
        vbox.AddChild(hbox);

        _preview = new TextureRect();
        _preview.CustomMinimumSize = new Vector2I(256, 256);
        _preview.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        hbox.AddChild(_preview);

        var infoVbox = new VBoxContainer();
        hbox.AddChild(infoVbox);

        _statusLabel = new Label();
        _statusLabel.Text = "Select an asset to preview";
        _statusLabel.AddThemeFontSizeOverride("font_size", 14 * 3);
        infoVbox.AddChild(_statusLabel);

        _pathLabel = new Label();
        _pathLabel.Text = "";
        _pathLabel.AddThemeFontSizeOverride("font_size", 12 * 3);
        _pathLabel.AddThemeColorOverride("font_color", Colors.LightGray);
        infoVbox.AddChild(_pathLabel);

        // Buttons
        var buttonHbox = new HBoxContainer();
        buttonHbox.AddSpacer(true);
        vbox.AddChild(buttonHbox);

        var cancelButton = new Button();
        cancelButton.Text = "Cancel";
        cancelButton.Pressed += OnCancelPressed;
        buttonHbox.AddChild(cancelButton);

        _selectButton = new Button();
        _selectButton.Text = "Select & Copy Path";
        _selectButton.Disabled = true;
        _selectButton.Pressed += OnSelectPressed;
        buttonHbox.AddChild(_selectButton);

        // Populate tree
        PopulateTree();
    }

    private void PopulateTree()
    {
        if (_vfs == null) return;

        _vfs.EnsureInitialized();
        
        _tree.Clear();
        var root = _tree.CreateItem();

        var sg3Names = _vfs.GetSG3Names();
        
        if (sg3Names.Length == 0)
        {
            var noData = _tree.CreateItem(root);
            noData.SetText(0, "No SG3 files found in res://Data/");
            return;
        }
        
        foreach (var sg3Name in sg3Names)
        {
            var dirItem = _tree.CreateItem(root);
            dirItem.SetText(0, sg3Name);
            dirItem.SetMetadata(0, $"dir:{sg3Name}");
            dirItem.SetIcon(0, GetFolderIcon());

            var imageCount = _vfs.GetImageCountFor(sg3Name);
            for (int i = 0; i < imageCount; i++)
            {
                var imgItem = _tree.CreateItem(dirItem);
                imgItem.SetText(0, $"{i:D3}");
                imgItem.SetMetadata(0, $"img:{sg3Name}:{i}");
            }
        }
    }

    private void OnTreeItemSelected()
    {
        var selected = _tree.GetSelected();
        if (selected == null) return;

        var metadata = selected.GetMetadata(0).AsString();
        
        if (metadata.StartsWith("img:"))
        {
            var parts = metadata.Split(":");
            var sg3Name = parts[1];
            var index = int.Parse(parts[2]);
            
            _selectedPath = $"vfs://{sg3Name}/{index}";
            var texture = _vfs.LoadTexture(_selectedPath);
            
            if (texture != null)
            {
                _preview.Texture = texture;
                _statusLabel.Text = $"{sg3Name}/{index:D3}";
                _pathLabel.Text = _selectedPath;
                _selectButton.Disabled = false;
            }
            else
            {
                _preview.Texture = null;
                _statusLabel.Text = "Failed to load texture";
                _pathLabel.Text = "";
                _selectButton.Disabled = true;
            }
        }
        else if (metadata.StartsWith("dir:"))
        {
            var sg3Name = metadata.Substring(4);
            _preview.Texture = null;
            _statusLabel.Text = $"{sg3Name} (folder)";
            _pathLabel.Text = "";
            _selectButton.Disabled = true;
        }
    }

    private void OnCancelPressed()
    {
        Hide();
        QueueFree();
    }

    private void OnSelectPressed()
    {
        if (!string.IsNullOrEmpty(_selectedPath))
        {
            GD.Print($"[VFS] Selected: {_selectedPath}");
            DisplayServer.ClipboardSet(_selectedPath);
            GD.Print($"[VFS] Path copied to clipboard");
            
            _onConfirmed?.Invoke(_selectedPath);
        }
        Hide();
        QueueFree();
    }

    private Texture2D GetFolderIcon()
    {
        return GetEditorInterface().GetBaseControl().GetThemeIcon("Folder", "EditorIcons");
    }

    private EditorInterface GetEditorInterface()
    {
        return (EditorInterface)Engine.GetSingleton("EditorInterface");
    }
}
