# VFS Plugin for Godot 4.6

Virtual File System plugin for loading Pharaoh game assets (.sg3, .555 files) via `vfs://` paths.

## ⚠️ Godot FileSystem Limitation

**Important**: Godot does **not** support custom filesystem protocols in the FileSystem panel. You **cannot**:
- Type `vfs://` in the FileSystem path bar and see contents
- See VFS folders alongside `res://` in the FileSystem panel

This is a **hardcoded engine limitation** - the FileSystem panel only shows `res://`.

## ✅ What DOES Work

### 1. In Code (Recommended)

```csharp
using Pharaoh.VFS;

// VFS initializes automatically on first access
var texture = VFSRuntime.Instance.LoadTexture("vfs://expansion/005");

if (texture != null)
{
    sprite.Texture = texture;
}
```

### 2. VFS Button in FileSystem Dock

After enabling the plugin, a **📂 VFS** button appears in the FileSystem dock toolbar:

1. Click the **📂 VFS** button
2. VFS Texture Selector dialog opens
3. Browse SG3 folders and click an image
4. Path is copied to clipboard (e.g., `vfs://expansion/005`)
5. Paste the path in your code

### 3. ResourceLoader

```csharp
// Also works via ResourceLoader
var texture = ResourceLoader.Load<ImageTexture>("vfs://expansion/005");
```

## Installation

1. Copy `addons/vfs_plugin/` to your project's `addons/` folder
2. Enable plugin: **Project → Tools → Plugins → VFS Plugin → Enable**
3. A **📂 VFS** button appears in the FileSystem dock

## Usage

### Loading Textures in Code

```csharp
using Godot;
using Pharaoh.VFS;

public partial class SpriteLoader : Node2D
{
    public override void _Ready()
    {
        // Load texture using vfs:// path
        // VFS initializes automatically on first call
        var texture = VFSRuntime.Instance.LoadTexture("vfs://expansion/005");
        
        if (texture != null)
        {
            GetNode<Sprite2D>("Sprite").Texture = texture;
        }
    }
}
```

### Path Formats

```csharp
// SG3 file images
var path1 = VFSPath.FromSG3("expansion", 5);      // "vfs://expansion/005"
var texture1 = VFSRuntime.Instance.LoadTexture(path1);

// Custom textures (runtime-generated)
var minimap = GenerateMinimap();
VFSRuntime.Instance.RegisterCustomTexture("minimap", minimap);
var customPath = VFSPath.FromCustom("minimap");   // "vfs://custom/minimap"
var texture2 = VFSRuntime.Instance.LoadTexture(customPath);
```

## Features

- ✅ **100% Memory-only** - No files written to disk
- ✅ **Lazy initialization** - VFS loads on first access (fast plugin startup)
- ✅ **vfs:// path prefix** - Use in code or via ResourceLoader
- ✅ **VFS Button** - Quick access from FileSystem dock
- ✅ **Texture Selector Dialog** - Visual browsing and selection
- ✅ **LRU texture cache** - Automatic memory management (default 512MB)
- ✅ **Custom textures** - Register runtime-generated images

## Plugin Structure

```
addons/vfs_plugin/
├── plugin.cfg                  # Plugin configuration
├── VFSPlugin.cs                # Editor plugin entry point
├── VFSRuntime.cs               # Main VFS runtime (lazy init)
├── VFSResourceLoader.cs        # ResourceFormatLoader for vfs://
├── VFSSelectorDialog.cs        # Visual texture selector
├── VFSDirectory.cs             # Directory structure
├── VFSTextureCache.cs          # LRU cache
├── VFSRegistry.cs              # Custom texture registry
├── VFSPath.cs                  # Path parsing
├── VFSMemoryInfo.cs            # Memory statistics
└── Core/                       # SG file parsing
    ├── SGImageLoader.cs
    └── Formats/
        ├── SGFile.cs
        ├── SGBitmap.cs
        ├── SGImage.cs
        ├── SGSprite.cs
        └── Util/
            ├── DataBuffer.cs
            └── FileCache.cs
```

## API Reference

### VFSRuntime

| Method | Description |
|--------|-------------|
| `Initialize(path)` | Initialize VFS, scan Data folder |
| `InitializeAsync(path)` | Async initialization |
| `LoadTexture(path)` | Load texture from vfs:// path |
| `TryLoadTexture(path, out tex)` | Try load with explicit success check |
| `RegisterCustomTexture(name, tex)` | Register runtime texture |
| `UnregisterCustomTexture(name)` | Remove custom texture |
| `ClearCache()` | Clear cached SG3 textures |
| `ClearAllTextures()` | Clear all textures including custom |
| `GetDirectoryInfo(name)` | Get SG3 file info |
| `GetAllDirectories()` | Get all SG3 files info |
| `GetMemoryUsage()` | Get memory statistics |

### Properties

| Property | Description |
|----------|-------------|
| `IsInitialized` | Whether VFS has been initialized |
| `IsInitializing` | Whether VFS is currently initializing |
| `MemoryUsage` | Current cache memory usage in bytes |
| `MaxMemoryUsage` | Configurable memory limit (default: 512MB) |

## Lazy Initialization

The plugin uses **lazy initialization** for fast startup:

```csharp
// Plugin loads instantly - no scanning
// VFS initializes when you first call:
VFSRuntime.Instance.LoadTexture("vfs://...");  // Triggers init
VFSRuntime.Instance.GetAllDirectories();        // Triggers init
```

## Troubleshooting

### "Data folder not found"
Ensure `res://Data/` exists and contains .sg3 files.

### "VFS not initialized"
The VFS auto-initializes on first access. Check:
- Data folder path is correct
- .sg3 files exist and are valid
- Check Output tab for errors

### VFS button not showing
- Ensure plugin is enabled: **Project → Tools → Plugins**
- Restart Godot editor
- Check Output tab for plugin load errors

### High memory usage
- Lower `MaxMemoryUsage` limit
- Call `ClearCache()` between scenes
- Use lazy loading (load textures on-demand)

## License

Part of the Pharaoh project.
