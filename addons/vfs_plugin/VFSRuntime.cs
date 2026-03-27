using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Pharaoh.VFS.Core;
using Pharaoh.VFS.Core.Formats;

namespace Pharaoh.VFS;

/// <summary>
/// Self-contained VFS Runtime for editor and game use.
/// Lazy initialization - only scans Data folder on first access.
/// Does not require autoload registration.
/// </summary>
public partial class VFSRuntime : Node
{
    private static VFSRuntime _instance;
    private VFSDirectory _root;
    private readonly VFSRegistry _registry = new();
    private bool _isInitialized;
    private bool _isInitializing;
    private string _dataFolderPath = "res://Data";
    private int _maxMemoryBytes = 536870912;

    public static VFSRuntime Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new VFSRuntime();
                var tree = Engine.GetMainLoop() as SceneTree;
                tree?.Root.AddChild(_instance);
            }
            return _instance;
        }
    }

    public bool IsInitialized => _isInitialized;
    public bool IsInitializing => _isInitializing;

    public int MemoryUsage
    {
        get
        {
            EnsureInitialized();
            if (_root == null) return 0;
            return GetTotalCacheMemory();
        }
    }

    public int MaxMemoryUsage
    {
        get => _maxMemoryBytes;
        set
        {
            _maxMemoryBytes = value;
            foreach (var dir in GetAllDirectoriesInternal())
            {
                dir.TextureCache.MaxMemoryBytes = value / Math.Max(1, GetAllDirectoriesInternal().Length);
            }
        }
    }

    /// <summary>
    /// Ensure VFS is initialized. Call this before accessing VFS data.
    /// Lazy initialization - only scans on first call.
    /// </summary>
    public void EnsureInitialized()
    {
        if (_isInitialized || _isInitializing) return;
        
        _isInitializing = true;
        Initialize(_dataFolderPath);
        _isInitializing = false;
    }

    public bool Initialize(string dataFolderPath = "res://Data")
    {
        if (_isInitialized)
        {
            GD.Print("[VFS] Already initialized");
            return true;
        }

        _dataFolderPath = dataFolderPath;
        var absolutePath = ProjectSettings.GlobalizePath(dataFolderPath);

        if (!Directory.Exists(absolutePath))
        {
            GD.PrintErr($"[VFS] Error: Data folder not found at {dataFolderPath}");
            return false;
        }

        GD.Print($"[VFS] Scanning {absolutePath} for SG3 files...");
        
        _root = new VFSDirectory("root", "", 0);
        var sg3Files = Directory.GetFiles(absolutePath, "*.sg3", SearchOption.AllDirectories);
        var sg3To555Map = BuildSG3To555Map(absolutePath);

        foreach (var sg3Path in sg3Files)
        {
            try
            {
                var relativePath = Path.GetRelativePath(absolutePath, sg3Path);
                var sg3Name = Path.GetFileNameWithoutExtension(relativePath);
                
                var sg555Path = sg3To555Map.TryGetValue(sg3Path, out var path555) ? path555 : null;
                var imageCount = GetImageCount(sg3Path, sg555Path);

                if (imageCount > 0)
                {
                    var dir = new VFSDirectory(sg3Name, sg3Path, imageCount);
                    _root.Children[sg3Name] = dir;
                }
                else
                {
                    GD.PrintErr($"[VFS] Warning: SG3 file {relativePath} contains no images");
                }
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[VFS] Error: Failed to load SG3 file {sg3Path}: {ex.Message}");
            }
        }

        _isInitialized = true;
        GD.Print($"[VFS] Initialized with {_root.Children.Count} SG3 files");
        return true;
    }

    public async Task<bool> InitializeAsync(string dataFolderPath = "res://Data")
    {
        return await Task.Run(() => Initialize(dataFolderPath));
    }

    public ImageTexture LoadTexture(string vfsPath)
    {
        // Lazy initialization
        EnsureInitialized();

        if (!_isInitialized)
        {
            GD.PrintErr("[VFS] Error: VFS not initialized and Data folder not found.");
            return null;
        }

        // Parse and normalize path (remove .png extension if present)
        var parsed = VFSPath.Parse(vfsPath);
        if (!parsed.IsValid)
        {
            GD.PrintErr($"[VFS] Error: Invalid path '{vfsPath}': {parsed.Error}");
            return null;
        }

        if (parsed.Type == VfsPathType.Custom)
        {
            var texture = _registry.GetTexture(parsed.CustomName!);
            if (texture == null)
            {
                GD.PrintErr($"[VFS] Error: Custom texture '{parsed.CustomName}' not found");
            }
            return texture;
        }

        if (_root!.Children.TryGetValue(parsed.SG3Name!, out var dir))
        {
            if (parsed.ImageIndex >= dir.ImageCount)
            {
                GD.PrintErr($"[VFS] Error: Image index {parsed.ImageIndex} out of range (0-{dir.ImageCount - 1})");
                return null;
            }

            var cached = dir.TextureCache.GetTexture(parsed.ImageIndex.Value);
            if (cached != null)
            {
                return cached;
            }

            try
            {
                var texture = SGImageLoader.LoadImage(dir.SourcePath, parsed.ImageIndex.Value);
                if (texture == null)
                {
                    GD.PrintErr($"[VFS] Error: Failed to load image {parsed.ImageIndex} from {dir.SourcePath}");
                    return null;
                }

                dir.TextureCache.SetTexture(parsed.ImageIndex.Value, texture);
                return texture;
            }
            catch (Exception ex)
            {
                GD.PrintErr($"[VFS] Error: Exception loading image: {ex.Message}");
                return null;
            }
        }
        
        GD.PrintErr($"[VFS] Error: SG3 file '{parsed.SG3Name}' not found");
        return null;
    }

    /// <summary>
    /// Load texture via Godot's ResourceLoader (for editor integration).
    /// </summary>
    public Resource LoadResource(string vfsPath)
    {
        return LoadTexture(vfsPath);
    }

    public bool TryLoadTexture(string vfsPath, out ImageTexture texture)
    {
        texture = LoadTexture(vfsPath);
        return texture != null;
    }

    public bool RegisterCustomTexture(string name, ImageTexture texture)
    {
        return _registry.Register(name, texture);
    }

    public bool UnregisterCustomTexture(string name)
    {
        return _registry.Unregister(name);
    }

    public void ClearCache()
    {
        if (_root == null) return;

        foreach (var dir in _root.Children.Values)
        {
            dir.TextureCache.Clear();
        }
        GD.Print("[VFS] Cache cleared");
    }

    public void ClearAllTextures()
    {
        ClearCache();
        _registry.Clear();
        GD.Print("[VFS] All textures cleared");
    }

    public VFSDirectoryInfo? GetDirectoryInfo(string sg3Name)
    {
        EnsureInitialized();
        if (_root == null || !_root.Children.TryGetValue(sg3Name, out var dir))
        {
            return null;
        }
        return dir.GetInfo();
    }

    public VFSDirectoryInfo[] GetAllDirectories()
    {
        EnsureInitialized();
        if (_root == null) return Array.Empty<VFSDirectoryInfo>();
        return GetAllDirectoriesInternal().Select(d => d.GetInfo()).ToArray();
    }

    public VFSMemoryInfo GetMemoryUsage()
    {
        EnsureInitialized();
        var totalBytes = GetTotalCacheMemory();
        var textureCount = GetTotalTextureCount();
        var customCount = _registry.GetCount();
        return new VFSMemoryInfo(totalBytes, textureCount, customCount, _maxMemoryBytes);
    }

    /// <summary>
    /// Get list of SG3 names for the selector dialog.
    /// </summary>
    public string[] GetSG3Names()
    {
        EnsureInitialized();
        if (_root == null) return Array.Empty<string>();
        return _root.Children.Keys.ToArray();
    }

    /// <summary>
    /// Get image count for a specific SG3 file.
    /// </summary>
    public int GetImageCountFor(string sg3Name)
    {
        EnsureInitialized();
        if (_root == null || !_root.Children.TryGetValue(sg3Name, out var dir))
        {
            return 0;
        }
        return dir.ImageCount;
    }

    private VFSDirectory[] GetAllDirectoriesInternal()
    {
        if (_root == null) return Array.Empty<VFSDirectory>();
        return _root.Children.Values.ToArray();
    }

    private int GetTotalCacheMemory()
    {
        if (_root == null) return 0;
        return _root.Children.Values.Sum(d => d.TextureCache.MemoryBytes);
    }

    private int GetTotalTextureCount()
    {
        if (_root == null) return 0;
        return _root.Children.Values.Sum(d => d.TextureCache.GetCachedCount());
    }

    private Dictionary<string, string> BuildSG3To555Map(string dataFolderPath)
    {
        var map = new Dictionary<string, string>();
        var sg3Files = Directory.GetFiles(dataFolderPath, "*.sg3", SearchOption.AllDirectories);

        foreach (var sg3Path in sg3Files)
        {
            var sg3Name = Path.GetFileNameWithoutExtension(sg3Path);
            var sg3Dir = Path.GetDirectoryName(sg3Path);
            var sg555Path = Path.Combine(sg3Dir!, sg3Name + ".555");

            if (File.Exists(sg555Path))
            {
                map[sg3Path] = sg555Path;
            }
        }

        return map;
    }

    private int GetImageCount(string sg3Path, string sg555Path)
    {
        try
        {
            var globalSg3Path = ProjectSettings.GlobalizePath(sg3Path);
            var sgFile = SGFile.FromPath(globalSg3Path);
            return sgFile.Images.Length;
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[VFS] Error: Failed to get image count for {sg3Path}: {ex.Message}");
            return 0;
        }
    }
}
