using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The people who till, sow and reap the farms of the floodplain, with an AnimatedSprite2D for each one.</summary>
public partial class CityFarmhands : Node2D
{
	private const string People = "Data/SprMain.sg3";
	private const int Sides = 8;

	// The image of the soil says how many frames there are, and how slow.
	private static readonly GameImage Soil = new("Pharaoh_General", 2169);

	private static readonly Dictionary<FarmWork, int> FirstImages = new() { [FarmWork.Sowing] = 6026, [FarmWork.Tilling] = 6130, [FarmWork.Reaping] = 6234 };

	// From the middle of the cell.
	private static readonly Vector2I Foot = new(1, -5);

	private readonly Dictionary<int, (AnimatedSprite2D Sprite, Farmhand Hand)> _shown = new();
	private readonly Dictionary<(FarmWork Work, int Side), (SpriteFrames Frames, Vector2 Offset)?> _animations = new();

	public void Show(CityTerrain terrain, IEnumerable<Farmhand> hands)
	{
		var gone = _shown.Keys.ToHashSet();
		foreach (var hand in hands)
		{
			if (Find(hand.Work, hand.Side) is not { } animation) continue;
			bool isNew = !gone.Remove(hand.Farm);
			if (!isNew && _shown[hand.Farm].Hand == hand) continue;
			var sprite = isNew ? new AnimatedSprite2D { Centered = false } : _shown[hand.Farm].Sprite;
			var (frame, progress) = (sprite.Frame, sprite.FrameProgress);
			sprite.SpriteFrames = animation.Frames;
			sprite.Offset       = animation.Offset;
			sprite.Position     = terrain.CenterOf(new Vector2(hand.At.X, hand.At.Y));
			if (isNew) AddChild(sprite);
			sprite.Play();
			sprite.SetFrameAndProgress(isNew ? hand.Farm % animation.Frames.GetFrameCount("default") : frame, progress); // turning is not starting again
			_shown[hand.Farm] = (sprite, hand);
		}
		foreach (int farm in gone)
		{
			_shown[farm].Sprite.QueueFree();
			_shown.Remove(farm);
		}
	}

	private (SpriteFrames Frames, Vector2 Offset)? Find(FarmWork work, int side)
	{
		if (_animations.TryGetValue((work, side), out var known)) return known;
		var found = SGImageLoader.LoadAnimation($"Data/{Soil.Archive}.sg3", Soil.Index, People, FirstImages[work] + side, Foot, Sides);
		return _animations[(work, side)] = found is { } animation ? CityAnimations.Make(animation.Frames, animation.Pace, animation.At) : null;
	}
}
