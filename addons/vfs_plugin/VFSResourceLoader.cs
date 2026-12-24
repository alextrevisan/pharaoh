using Godot;
using Pharaoh.Core.Vfs;
using Pharaoh.Scripts.Core;

namespace Pharaoh.VFS;

/// <summary>
/// Makes Godot load vfs://Archive.sg3/group/index.png straight from the original data.
/// [GlobalClass] registers the loader by itself, in the editor and in the game; [Tool] lets it run in the editor.
/// </summary>
[Tool]
[GlobalClass]
public partial class VFSResourceLoader : ResourceFormatLoader
{
	private static bool IsVfs(string path) => path.StartsWith(VfsPath.Scheme);

	public override string[] _GetRecognizedExtensions() => [];

	public override bool _RecognizePath(string path, StringName type) => IsVfs(path);

	public override bool _HandlesType(StringName type) => type == "Texture2D";

	public override string _GetResourceType(string path) => IsVfs(path) ? "Texture2D" : "";

	public override bool _Exists(string path) => VfsPath.Parse(path) != null;

	public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
	{
		Texture2D texture = SGImageLoader.LoadVfs(path);

		// Never fail: without the game data, the scene still opens and keeps the reference when saved.
		return texture ?? new PlaceholderTexture2D { Size = new Vector2(64, 64) };
	}
}
