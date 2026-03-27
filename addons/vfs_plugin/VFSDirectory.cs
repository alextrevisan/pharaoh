using System.Collections.Generic;
using Godot;

namespace Pharaoh.VFS;

public struct VFSDirectoryInfo
{
    public string Name { get; init; }
    public string SourcePath { get; init; }
    public int ImageCount { get; init; }
    public int CachedCount { get; init; }

    public VFSDirectoryInfo(string name, string sourcePath, int imageCount, int cachedCount = 0)
    {
        Name = name;
        SourcePath = sourcePath;
        ImageCount = imageCount;
        CachedCount = cachedCount;
    }
}

public class VFSDirectory
{
    public string Name { get; }
    public string SourcePath { get; }
    public int ImageCount { get; }
    public VFSDirectory Parent { get; }
    public Dictionary<string, VFSDirectory> Children { get; } = new();
    public VFSTextureCache TextureCache { get; }

    public VFSDirectory(string name, string sourcePath, int imageCount, VFSDirectory parent = null)
    {
        Name = name;
        SourcePath = sourcePath;
        ImageCount = imageCount;
        Parent = parent;
        TextureCache = new VFSTextureCache();
    }

    public VFSDirectoryInfo GetInfo() => new(Name, SourcePath, ImageCount, TextureCache.GetCachedCount());
}
