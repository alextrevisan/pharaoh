using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What moves over the buildings, such as flames and people at work, with an AnimatedSprite2D for each one.</summary>
public partial class CityAnimations : Node2D
{
	// Each pace is this much slower than the one before.
	private const float PaceSeconds = 0.02f;

	// Enough to come after the building itself, and before what is in the next row.
	private const float OverBuilding = 0.5f;

	// The roof of a storage yard is not in the image of its first cell, nor among the frames of it. The place was measured.
	private static readonly GameImage Yard = new("Pharaoh_General", 1352);
	private const int YardRoof = 1369;
	private static readonly Vector2I RoofPlace = new(-4, -42);

	// Those who work in the mines, quarries, yards and granaries, and the performers, come from another archive. The place is that of their point of support.
	private const string People = "Data/SprAmbient.sg3";
	private const int Keeper = 2701, Scribe = 2646, Miner = 2670, FirstQuarryman = 2687, SecondQuarryman = 2694;
	private const int Dancer = 103, Juggler = 139, Drummer = 190, Harpist = 202;
	private static readonly (int First, Vector2I At)[] Quarrymen = [(FirstQuarryman, new(90, 17)), (SecondQuarryman, new(40, 20))];
	private static readonly Dictionary<GameImage, (int First, Vector2I At)[]> Workers = new()
	{
		[Yard] = [(Keeper, new(22, 24))],
		[new GameImage("Pharaoh_General", 2284)] = [(Scribe, new(113, 3))],
		[new GameImage("Pharaoh_General", 925)] = Quarrymen,
		[new GameImage("Pharaoh_General", 928)] = Quarrymen,
		[new GameImage("Pharaoh_General", 931)] = Quarrymen,
		[new GameImage("Pharaoh_General", 933)] = Quarrymen,
		[new GameImage("Pharaoh_General", 926)] = [(Miner, new(54, 15))],
		[new GameImage("Pharaoh_General", 927)] = [(Miner, new(54, 15))],
		[new GameImage("Pharaoh_General", 930)] = [(Miner, new(54, 15))],
		[new GameImage("Pharaoh_General", 1069)] = [(Dancer, new(108, 1))],
		[new GameImage("Pharaoh_General", 1070)] = [(Harpist, new(82, 14))],
		[new GameImage("Pharaoh_General", 1094)] = [(Juggler, new(29, 14))],
		[new GameImage("Pharaoh_General", 1095)] = [(Drummer, new(52, -3))],
		[new GameImage("Pharaoh_General", 1098)] = [(Harpist, new(20, 0))],
		[new GameImage("Pharaoh_General", 1099)] = [(Dancer, new(64, 0))],
	};

	private readonly Dictionary<Vector2I, (GameImage Image, int MirroredIn, ShoreWork? OnShore, AnimatedSprite2D[] Sprites)> _shown = new();
	private readonly Dictionary<GameImage, (SpriteFrames Frames, Vector2 Offset)[]> _animations = new();
	private readonly Dictionary<(GameImage, ShoreWork), (SpriteFrames Frames, Vector2 Offset)[]> _onShore = new();

	/// <summary>Runs the animations of these images, and no others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<((int X, int Y) At, GameImage Image, bool HasWorkers, int MirroredIn, ShoreWork? OnShore)> images)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var ((x, y), image, hasWorkers, mirroredIn, onShore) in images)
		{
			var cell = new Vector2I(x, y);
			if ((onShore is { } work ? Find(image, work) : Find(image, hasWorkers)) is not { Length: > 0 } animations) continue;
			if (_shown.TryGetValue(cell, out var shown) && shown.Image == image && shown.MirroredIn == mirroredIn && shown.OnShore == onShore && shown.Sprites.Length == animations.Length)
			{
				gone.Remove(cell);
				continue;
			}
			if (gone.Remove(cell)) Free(shown.Sprites);
			_shown[cell] = (image, mirroredIn, onShore, animations.Select(animation => Play(animation, terrain.CenterOf(cell), x * 7 + y * 3, mirroredIn)).ToArray());
		}
		foreach (var cell in gone)
		{
			Free(_shown[cell].Sprites);
			_shown.Remove(cell);
		}
	}

	private AnimatedSprite2D Play((SpriteFrames Frames, Vector2 Offset) animation, Vector2 center, int start, int mirroredIn)
	{
		var offset = mirroredIn > 0 ? Mirror(animation.Offset, animation.Frames.GetFrameTexture("default", 0).GetWidth(), mirroredIn) : animation.Offset;
		var sprite = new AnimatedSprite2D
		{
			SpriteFrames = animation.Frames,
			Centered     = false,
			Position     = center + new Vector2(0, OverBuilding),
			FlipH        = mirroredIn > 0,
			Offset       = offset - new Vector2(0, OverBuilding),
		};
		AddChild(sprite);
		sprite.Play();
		// Otherwise the flames of a building would all move together.
		sprite.Frame = start % animation.Frames.GetFrameCount("default");
		return sprite;
	}

	/// <summary>Where the corner of something goes when the building under it, this many cells wide, is seen as in a mirror.</summary>
	internal static Vector2 Mirror(Vector2 offset, int width, int size) => new(size * CellWidth - Spacing + 2 * SingleCell.X - offset.X - width, offset.Y);
	private const int CellWidth = 60, Spacing = 2;

	private static void Free(AnimatedSprite2D[] sprites)
	{
		foreach (var sprite in sprites) sprite.QueueFree();
	}

	private (SpriteFrames Frames, Vector2 Offset)[] Find(GameImage image, bool hasWorkers)
	{
		if (_animations.TryGetValue(image, out var known)) return image == Yard && !hasWorkers ? known[^1..] : known;
		string archive = $"Data/{image.Archive}.sg3";
		if (RoofOver(image) is { } roof)
		{
			// Whoever works there stands under the roof.
			_animations[image] = [..LoadWorkers(image, archive), (OfOne(roof.Texture), roof.Offset)];
			return Find(image, hasWorkers);
		}
		if (Workers.ContainsKey(image)) return _animations[image] = LoadWorkers(image, archive).ToArray();
		return _animations[image] = SGImageLoader.LoadAnimation(archive, image.Index) is { } found ? [Make(found.Frames, found.Pace, CornerOf(found.Size) + found.At)] : [];
	}

	private (SpriteFrames Frames, Vector2 Offset)[] Find(GameImage image, ShoreWork work)
	{
		if (_onShore.TryGetValue((image, work), out var known)) return known;
		var found = SGImageLoader.LoadAnimation($"Data/{image.Archive}.sg3", image.Index, People, work.First, new Vector2I(work.X, work.Y), work.Step, work.Most);
		return _onShore[(image, work)] = found is { } animation ? [Make(animation.Frames, animation.Pace, SingleCell + animation.At)] : [];
	}

	/// <summary>What stands over an image even with nobody there, and its corner from the middle of the cell. Null for the others.</summary>
	public static (Texture2D Texture, Vector2 Offset)? RoofOver(GameImage image) =>
		image == Yard && SGImageLoader.LoadImage($"Data/{image.Archive}.sg3", YardRoof) is { } roof ? (roof, SingleCell + RoofPlace) : null;

	private static SpriteFrames OfOne(Texture2D texture)
	{
		var frames = new SpriteFrames();
		frames.AddFrame("default", texture);
		return frames;
	}

	// An image starts at the left of its cell, which is in the middle row of the building, and ends half a building below.
	private static Vector2 CornerOf(Vector2I size) => new(-30, (size.X + 2) / 4 - size.Y - 1);

	// People are placed from the corner of the first cell, however tall the building is.
	internal static readonly Vector2 SingleCell = CornerOf(new Vector2I(58, 30));

	private static IEnumerable<(SpriteFrames, Vector2)> LoadWorkers(GameImage image, string archive) =>
		Workers[image].Select(worker => SGImageLoader.LoadAnimation(archive, image.Index, People, worker.First, worker.At))
			.OfType<(Texture2D[] Frames, Vector2I At, int Pace)>().Select(found => Make(found.Frames, found.Pace, SingleCell + found.At));

	internal static (SpriteFrames, Vector2) Make(Texture2D[] images, int pace, Vector2 offset)
	{
		var frames = new SpriteFrames();
		frames.SetAnimationSpeed("default", 1 / (PaceSeconds * (pace + 1)));
		foreach (var frame in images) frames.AddFrame("default", frame);
		return (frames, offset);
	}
}
