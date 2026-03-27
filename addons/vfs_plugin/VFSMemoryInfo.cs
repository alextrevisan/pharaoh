namespace Pharaoh.VFS;

public struct VFSMemoryInfo
{
    public int TotalBytes { get; init; }
    public int TextureCount { get; init; }
    public int CustomCount { get; init; }
    public int MaxBytes { get; init; }
    public float UsagePercent { get; init; }

    public VFSMemoryInfo(int totalBytes, int textureCount, int customCount, int maxBytes)
    {
        TotalBytes = totalBytes;
        TextureCount = textureCount;
        CustomCount = customCount;
        MaxBytes = maxBytes;
        UsagePercent = maxBytes > 0 ? (float)totalBytes / maxBytes : 0f;
    }
}
