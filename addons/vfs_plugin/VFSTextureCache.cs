using System;
using System.Collections.Generic;
using Godot;

namespace Pharaoh.VFS;

public class VFSTextureCache
{
    private readonly Dictionary<int, ImageTexture> _textures = new();
    private readonly Dictionary<int, long> _accessTime = new();
    private int _memoryBytes;
    private int _maxMemoryBytes;

    public int MemoryBytes => _memoryBytes;
    public int MaxMemoryBytes
    {
        get => _maxMemoryBytes;
        set => _maxMemoryBytes = value;
    }

    public VFSTextureCache(int maxMemoryBytes = 536870912)
    {
        _maxMemoryBytes = maxMemoryBytes;
    }

    public ImageTexture GetTexture(int index)
    {
        if (!_textures.TryGetValue(index, out var texture))
        {
            return null;
        }

        _accessTime[index] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return texture;
    }

    public void SetTexture(int index, ImageTexture texture)
    {
        if (_textures.TryGetValue(index, out var existing))
        {
            _memoryBytes -= EstimateTextureMemory(existing);
        }

        _textures[index] = texture;
        _accessTime[index] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        _memoryBytes += EstimateTextureMemory(texture);

        while (_memoryBytes > _maxMemoryBytes && _textures.Count > 0)
        {
            EvictOldest();
        }
    }

    public void EvictOldest()
    {
        if (_textures.Count == 0) return;

        long oldestTime = long.MaxValue;
        int oldestIndex = -1;

        foreach (var kvp in _accessTime)
        {
            if (kvp.Value < oldestTime)
            {
                oldestTime = kvp.Value;
                oldestIndex = kvp.Key;
            }
        }

        if (oldestIndex >= 0 && _textures.TryGetValue(oldestIndex, out var texture))
        {
            _memoryBytes -= EstimateTextureMemory(texture);
            _textures.Remove(oldestIndex);
            _accessTime.Remove(oldestIndex);
        }
    }

    public void Clear()
    {
        _textures.Clear();
        _accessTime.Clear();
        _memoryBytes = 0;
    }

    public int GetCachedCount() => _textures.Count;

    private int EstimateTextureMemory(ImageTexture texture)
    {
        var image = texture.GetImage();
        if (image == null) return 0;

        int bytesPerPixel = 4; // Default to RGBA
        return image.GetWidth() * image.GetHeight() * bytesPerPixel;
    }
}
