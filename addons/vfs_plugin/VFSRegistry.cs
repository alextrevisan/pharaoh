using System.Collections.Generic;
using Godot;

namespace Pharaoh.VFS;

public class VFSRegistry
{
    private readonly Dictionary<string, ImageTexture> _customTextures = new();
    private readonly HashSet<string> _customPaths = new();

    public bool Register(string name, ImageTexture texture)
    {
        if (string.IsNullOrEmpty(name))
        {
            GD.PrintErr("[VFS] Error: Custom texture name cannot be empty");
            return false;
        }

        if (name.Contains('/') || name.Contains('\\'))
        {
            GD.PrintErr($"[VFS] Error: Custom texture name '{name}' cannot contain slashes");
            return false;
        }

        if (_customTextures.ContainsKey(name))
        {
            GD.PrintErr($"[VFS] Error: Custom texture '{name}' already registered");
            return false;
        }

        _customTextures[name] = texture;
        _customPaths.Add($"vfs://custom/{name}");
        GD.Print($"[VFS] Registered custom texture: {name}");
        return true;
    }

    public bool Unregister(string name)
    {
        if (!_customTextures.ContainsKey(name))
        {
            return false;
        }

        _customTextures.Remove(name);
        _customPaths.Remove($"vfs://custom/{name}");
        return true;
    }

    public ImageTexture GetTexture(string name)
    {
        return _customTextures.TryGetValue(name, out var texture) ? texture : null;
    }

    public void Clear()
    {
        _customTextures.Clear();
        _customPaths.Clear();
    }

    public int GetCount() => _customTextures.Count;

    public IEnumerable<string> GetNames() => _customTextures.Keys;
}
