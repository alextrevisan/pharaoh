using Godot;

namespace Pharaoh.VFS;

public enum VfsPathType
{
    SG3File,
    Custom
}

public struct VfsPathInfo
{
    public bool IsValid { get; init; }
    public VfsPathType Type { get; init; }
    public string SG3Name { get; init; }
    public int? ImageIndex { get; init; }
    public string CustomName { get; init; }
    public string Error { get; init; }

    public static VfsPathInfo Invalid(string error) => new()
    {
        IsValid = false,
        Error = error
    };

    public static VfsPathInfo SG3(string sg3Name, int imageIndex) => new()
    {
        IsValid = true,
        Type = VfsPathType.SG3File,
        SG3Name = sg3Name,
        ImageIndex = imageIndex
    };

    public static VfsPathInfo Custom(string name) => new()
    {
        IsValid = true,
        Type = VfsPathType.Custom,
        CustomName = name
    };
}

public static class VFSPath
{
    private const string VfsPrefix = "vfs://";
    private const string CustomPrefix = "custom/";

    public static string FromSG3(string sg3Name, int imageIndex)
    {
        return $"{VfsPrefix}{sg3Name}/{imageIndex}";
    }

    public static string FromCustom(string name)
    {
        return $"{VfsPrefix}{CustomPrefix}{name}";
    }

    public static VfsPathInfo Parse(string vfsPath)
    {
        if (string.IsNullOrEmpty(vfsPath))
        {
            return VfsPathInfo.Invalid("Path is null or empty");
        }

        if (!vfsPath.StartsWith(VfsPrefix))
        {
            return VfsPathInfo.Invalid($"Path must start with '{VfsPrefix}'");
        }

        var pathPart = vfsPath.Substring(VfsPrefix.Length);

        if (pathPart.StartsWith(CustomPrefix))
        {
            var name = pathPart.Substring(CustomPrefix.Length);
            if (string.IsNullOrEmpty(name))
            {
                return VfsPathInfo.Invalid("Custom texture name is required");
            }
            return VfsPathInfo.Custom(name);
        }

        var slashIndex = pathPart.LastIndexOf('/');
        if (slashIndex <= 0 || slashIndex >= pathPart.Length - 1)
        {
            return VfsPathInfo.Invalid("Invalid path format. Expected: vfs://{sg3name}/{index}");
        }

        var sg3Name = pathPart.Substring(0, slashIndex);
        var indexPart = pathPart.Substring(slashIndex + 1);

        if (string.IsNullOrEmpty(sg3Name))
        {
            return VfsPathInfo.Invalid("SG3 name is required");
        }

        if (!int.TryParse(indexPart, out var imageIndex) || imageIndex < 0)
        {
            return VfsPathInfo.Invalid($"Invalid image index: '{indexPart}'. Must be a non-negative integer");
        }

        return VfsPathInfo.SG3(sg3Name, imageIndex);
    }
}
