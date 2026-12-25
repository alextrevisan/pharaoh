using System.Collections.Concurrent;
using Godot;
using Pharaoh.Core.Vfs;
using pharaoh.Scripts.Core;
using Pharaoh.Scripts.Core;

namespace Pharaoh.VFS;

/// <summary>
/// Makes Godot load vfs:// images, atlases, fonts and sounds straight from the original data (see README.md).
/// [GlobalClass] registers the loader by itself, in the editor and in the game; [Tool] lets it run in the editor.
/// </summary>
[Tool]
[GlobalClass]
public partial class VFSResourceLoader : ResourceFormatLoader
{
	// A precaution against "Handle is not initialized", which sometimes appears when a scene opens. A resource collected
	// while still in the cache of Godot could explain it, but that was not proven: the error comes and goes by itself.
	private static readonly ConcurrentDictionary<string, Resource> Kept = new();

	private static bool IsVfs(string path) => path.StartsWith(VfsPath.Scheme);

	public override string[] _GetRecognizedExtensions() => [];

	public override bool _RecognizePath(string path, StringName type) => IsVfs(path);

	public override bool _HandlesType(StringName type) => 
		type == "Texture2D" || type == "FontFile" || type == "AudioStream" || type == "AudioStreamWAV" || type == "AudioStreamMP3";

	public override string _GetResourceType(string path) =>
		
		!IsVfs(path) ? ""
		: PharaohFont.IsFontPath(path) ? "FontFile"
		: SoundFile.IsSoundPath(path) ? (SoundFile.IsWav(path) ? "AudioStreamWAV" : "AudioStreamMP3")
		: "Texture2D";

	public override bool _Exists(string path) =>
		PharaohFont.IsFontPath(path) || SoundFile.IsSoundPath(path) || VfsPath.Parse(path) != null || VfsAtlas.Parse(path) != null;

	// Never fails: without the game data, the scene still opens and keeps the reference when saved.
	public override Variant _Load(string path, string originalPath, bool useSubThreads, int cacheMode)
	{
		var resource = Load(path);
		Kept[path] = resource;
		return resource;
	}

	private static Resource Load(string path)
	{
		if (PharaohFont.IsFontPath(path))
			return PharaohFont.Load(path) ?? new FontFile();

		if (SoundFile.IsSoundPath(path))
			return SoundFile.Load(path) ?? (SoundFile.IsWav(path) ? new AudioStreamWav() : new AudioStreamMP3());

		Texture2D texture = VfsAtlas.Parse(path) is { } atlas ? SGImageLoader.LoadAtlas(atlas) : SGImageLoader.LoadVfs(path);
		return texture ?? new PlaceholderTexture2D { Size = new Vector2(64, 64) };
	}
}
