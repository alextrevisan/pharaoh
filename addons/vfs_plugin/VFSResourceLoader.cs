using Godot;
using Pharaoh.Core.Vfs;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace Pharaoh.VFS;

/// <summary>
/// Makes Godot load vfs:// images, mosaics and fonts straight from the original data (see README.md).
/// [GlobalClass] registers the loader by itself, in the editor and in the game; [Tool] lets it run in the editor.
/// </summary>
[Tool]
[GlobalClass]
public partial class VFSResourceLoader : ResourceFormatLoader
{
	private static bool IsVfs(string path) => path.StartsWith(VfsPath.Scheme);

	public override string[] _GetRecognizedExtensions() => [];

	public override bool _RecognizePath(string path, StringName type) => IsVfs(path);

	public override bool _HandlesType(StringName type) => type == "Texture2D" || type == "FontFile";

	public override string _GetResourceType(string path) =>
		!IsVfs(path) ? "" : PharaohFont.IsFontPath(path) ? "FontFile" : "Texture2D";

	public override bool _Exists(string path) =>
		PharaohFont.IsFontPath(path) || VfsPath.Parse(path) != null || VfsAtlas.Parse(path) != null;

	// Never fails: without the game data, the scene still opens and keeps the reference when saved.
	public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
	{
		if (PharaohFont.IsFontPath(path))
			return PharaohFont.Load(path) ?? new FontFile();

		Texture2D texture = VfsAtlas.Parse(path) is { } atlas ? SGImageLoader.LoadAtlas(atlas) : SGImageLoader.LoadVfs(path);
		return texture ?? new PlaceholderTexture2D { Size = new Vector2(64, 64) };
	}
}
