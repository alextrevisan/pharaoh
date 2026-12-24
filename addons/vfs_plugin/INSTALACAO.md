# Installing the VFS Plugin

## Plugin Structure

The plugin is now **self-contained** and includes every dependency it needs:

```
addons/vfs_plugin/
├── plugin.cfg              # Plugin configuration
├── VFSPlugin.cs            # Editor entry point
├── README.md               # This file
├── Editor/
│   └── VFSBrowserDock.cs   # VFS browser dock
└── Core/                   # Included dependencies
    ├── SGImageLoader.cs    # SG3/555 image loading
    └── Formats/
        ├── SGFile.cs       # .sg3 file parsing
        ├── SGBitmap.cs     # Bitmap records
        ├── SGImage.cs      # Image extraction
        ├── SGSprite.cs     // Sprite data
        └── Util/
            ├── DataBuffer.cs    # Binary reading
            └── FileCache.cs     # File cache
```

## Using It in Another Project

### Step 1: Copy the Plugin Folder

Copy the **whole** `addons/vfs_plugin/` folder to your project:

```bash
cp -r addons/vfs_plugin/ /path/to/your/project/addons/
```

### Step 2: Copy the VFS Runtime

Copy the runtime files to `Scripts/Core/VFS/`:

```bash
mkdir -p Scripts/Core/VFS/
cp Scripts/Core/VFS/*.cs Scripts/Core/VFS/README.md /path/to/your/project/Scripts/Core/VFS/
```

### Step 3: Register the Autoload

In Godot, go to **Project Settings → Autoload** and add:

| Path | Name |
|------|------|
| `Scripts/Core/VFS/VFSRuntime.cs` | `VFSRuntime` |

### Step 4: Enable the Plugin

In the Godot editor:
1. **Project → Tools → Plugins**
2. Find **"VFS Plugin"** in the list
3. Check **"Enable"**

### Step 5: Set Up the Data Folder

Make sure your `Data/` folder has `.sg3` and `.555` files:

```text
res://Data/
├── Expansion.sg3
├── Expansion.555
├── Pharaoh.sg3
└── Pharaoh.555
```

### Step 6: Initialize in Code

```csharp
using Godot;
using Pharaoh.Core.VFS;

public partial class GameInitializer : Node
{
    public override void _Ready()
    {
        if (!VFSRuntime.Instance.Initialize())
        {
            GD.PrintErr("VFS initialization failed");
            return;
        }
        
        GD.Print("VFS initialized!");
    }
}
```

## Dependencies

The plugin **does NOT need** external dependencies besides Godot 4.6+ and .NET 6+.

All the classes it needs are in the `Core/` folder:
- ✅ SGImageLoader
- ✅ SGFile, SGBitmap, SGImage, SGSprite
- ✅ DataBuffer, FileCache

## Updating

To update from an earlier version:

1. Delete the old `addons/vfs_plugin/` folder
2. Copy the new version
3. Make sure `Scripts/Core/VFS/` is up to date
4. Rebuild the project: `dotnet build`

## Troubleshooting

### "VFSRuntime.Instance" not found

Make sure the autoload is registered in **Project Settings → Autoload**.

### "Data folder not found"

Make sure the `res://Data/` folder exists and has `.sg3` files.

### Build errors

Run:
```bash
dotnet clean
dotnet build
```

## Usage

See the main `README.md` for usage examples.
