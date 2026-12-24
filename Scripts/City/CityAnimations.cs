using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What moves over the buildings, such as flames and people at work, one AnimatedSprite2D each.</summary>
public partial class CityAnimations : Node2D
{
	// Each pace is this much slower than the one before.
	private const float PaceSeconds = 0.02f;

	// Enough to come after the building itself, and before what is in the next row.
	private const float OverBuilding = 0.5f;

	// The roof of a storage yard is not in the image of its first cell, nor among the frames of it. The place was measured.
	private static readonly GameImage Yard = new("Pharaoh_General", 1352);
	private const int YardRoof = 1369;
	private static readonly Vector2I RoofPlace = new(-2, -39);

	private readonly Dictionary<Vector2I, (GameImage Image, AnimatedSprite2D Sprite)> _shown = new();
	private readonly Dictionary<GameImage, (SpriteFrames Frames, Vector2 Offset)?> _animations = new();

	/// <summary>Runs the animations of these images, and no others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<((int X, int Y) At, GameImage Image)> images)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var ((x, y), image) in images)
		{
			var cell = new Vector2I(x, y);
			if (Find(image) is not { } animation) continue;
			if (_shown.TryGetValue(cell, out var shown) && shown.Image == image)
			{
				gone.Remove(cell);
				continue;
			}
			if (gone.Remove(cell)) shown.Sprite.QueueFree();
			var sprite = new AnimatedSprite2D
			{
				SpriteFrames = animation.Frames,
				Centered     = false,
				Position     = terrain.CenterOf(cell) + new Vector2(0, OverBuilding),
				Offset       = animation.Offset - new Vector2(0, OverBuilding),
			};
			AddChild(sprite);
			sprite.Play();
			// Otherwise the flames of a building would all move together.
			sprite.Frame  = (x * 7 + y * 3) % animation.Frames.GetFrameCount("default");
			_shown[cell] = (image, sprite);
		}
		foreach (var cell in gone)
		{
			_shown[cell].Sprite.QueueFree();
			_shown.Remove(cell);
		}
	}

	private (SpriteFrames Frames, Vector2 Offset)? Find(GameImage image)
	{
		if (_animations.TryGetValue(image, out var known)) return known;
		if (image == Yard && SGImageLoader.LoadImage($"Data/{image.Archive}.sg3", YardRoof) is { } roof)
			return _animations[image] = Make(([roof], RoofPlace, 0, new Vector2I(58, 30)));
		return _animations[image] = SGImageLoader.LoadAnimation($"Data/{image.Archive}.sg3", image.Index) is { } found ? Make(found) : null;
	}

	private static (SpriteFrames, Vector2) Make((Texture2D[] Frames, Vector2I At, int Pace, Vector2I Size) animation)
	{
		var frames = new SpriteFrames();
		frames.SetAnimationSpeed("default", 1 / (PaceSeconds * (animation.Pace + 1)));
		foreach (var frame in animation.Frames) frames.AddFrame("default", frame);
		// The image starts at the left of its cell, which is in the middle row of the building, and ends half a building below.
		var corner = new Vector2(-30, (animation.Size.X + 2) / 4 - animation.Size.Y);
		return (frames, corner + animation.At);
	}
}
