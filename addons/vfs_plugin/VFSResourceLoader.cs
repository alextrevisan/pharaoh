using Godot;
using System;

namespace Pharaoh.VFS;

/// <summary>
/// Custom ResourceFormatLoader for vfs:// paths.
/// Allows Godot to load textures via vfs:// in the editor resource selector.
/// </summary>
public partial class VFSResourceLoader : ResourceFormatLoader
{
    private VFSRuntime _vfs;

    public VFSResourceLoader()
    {
        GD.Print("[VFS] ResourceLoader created");
    }

    public void SetVFSRuntime(VFSRuntime vfs)
    {
        _vfs = vfs;
    }

    public override string[] _GetRecognizedExtensions()
    {
        return new[] { "vft" }; // VFS Texture - virtual extension
    }

    public override string _GetResourceType(string path)
    {
        if (path.StartsWith("vfs://"))
        {
            return "Texture2D";
        }
        return base._GetResourceType(path);
    }

    public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
    {
        if (_vfs == null)
        {
            _vfs = VFSRuntime.Instance;
        }

        if (!_vfs.IsInitialized)
        {
            _vfs.EnsureInitialized();
        }

        if (!_vfs.IsInitialized)
        {
            GD.PrintErr($"[VFS] ResourceLoader: VFS not initialized when loading {path}");
            return new Variant();
        }

        var texture = _vfs.LoadTexture(path);
        if (texture == null)
        {
            GD.PrintErr($"[VFS] ResourceLoader: Failed to load {path}");
            return new Variant();
        }

        GD.Print($"[VFS] ResourceLoader: Loaded {path}");
        return Variant.From(texture);
    }

    public override long _GetResourceUid(string path)
    {
        // Generate a pseudo-UID based on path hash
        return path.GetHashCode();
    }
}
