using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The people and animals of the city, one Sprite2D each.</summary>
public partial class CityFigures : Node2D
{
	private const string Archive = "Data/SprMain.sg3";

	// Measured in the original: the foot is slightly below the middle of the cell.
	private static readonly Vector2 Foot = new(1, 10);

	private const int LayerHeight = 15; // bricks of a monument

	private readonly Dictionary<int, Sprite2D> _sprites = new();
	private readonly Dictionary<int, (ImageTexture Texture, Vector2I Foot)?> _images = new();

	/// <summary>Shows these figures and hides the others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<VisibleFigure> figures)
	{
		var gone = _sprites.Keys.ToHashSet();
		foreach (var figure in figures)
		{
			if (Find(figure.Image) is not { } image) continue;
			gone.Remove(figure.Id);
			if (!_sprites.TryGetValue(figure.Id, out var sprite))
			{
				sprite = new Sprite2D { Centered = false };
				_sprites[figure.Id] = sprite;
				AddChild(sprite);
			}
			sprite.Texture  = image.Texture;
			sprite.Offset   = Foot - image.Foot;
			sprite.Position = terrain.CenterOf(new Vector2(figure.X, figure.Y)) + Vector2.Up * figure.Layers * LayerHeight;
			ShowCart(sprite, figure.Cart);
		}
		foreach (int id in gone)
		{
			_sprites[id].QueueFree();
			_sprites.Remove(id);
		}
	}

	private void ShowCart(Sprite2D figure, VisibleCart? cart)
	{
		var sprite = figure.GetChildCount() > 0 ? figure.GetChild<Sprite2D>(0) : null;
		if (cart is not { } shown || Find(shown.Image) is not { } image)
		{
			sprite?.Hide();
			return;
		}
		if (sprite == null) figure.AddChild(sprite = new Sprite2D { Centered = false });
		sprite.Texture          = image.Texture;
		sprite.Offset           = Foot - image.Foot;
		sprite.Position         = new Vector2(shown.X, shown.Y);
		sprite.ShowBehindParent = shown.Y < 0;
		sprite.Show();
	}

	private (ImageTexture Texture, Vector2I Foot)? Find(int index)
	{
		if (!_images.TryGetValue(index, out var image)) _images[index] = image = SGImageLoader.LoadSprite(Archive, index);
		return image;
	}
}
