using System.Collections.Generic;
using System.Linq;
using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Core.Simulation;
using Pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The people and animals of the city, one Sprite2D each.</summary>
public partial class CityFigures : Node2D
{
	private const string Archive = "Data/SprMain.sg3";

	// Measured in the original: the foot is slightly below the middle of the cell.
	private static readonly Vector2 Foot = new(1, 10);

	/// <summary>Of the soldiers of the company that stands out.</summary>
	[Export] public Color Lit { get; set; } = new(1.8f, 0.55f, 0.45f);

	private const int LayerHeight = 15; // bricks of a monument

	private readonly Dictionary<int, Sprite2D> _sprites = new();
	private readonly Dictionary<int, int> _companies = new(); // of the figures that have one
	private int _lit;
	private readonly Dictionary<(string Archive, int Index), (ImageTexture Texture, Vector2I Foot)?> _images = new();

	/// <summary>How many figures stand out now.</summary>
	public int LitCount => _lit == 0 ? 0 : _companies.Values.Count(company => company == _lit);

	/// <summary>The soldiers of this company stand out, or nobody if it is zero.</summary>
	public void Light(int company)
	{
		if (company == _lit) return;
		_lit = company;
		foreach (var (id, each) in _companies) _sprites[id].Modulate = ColorOf(each);
	}

	private Color ColorOf(int company) => company == _lit && company != 0 ? Lit : Colors.White;

	/// <summary>Shows these figures and hides the others.</summary>
	public void Show(CityTerrain terrain, IEnumerable<VisibleFigure> figures)
	{
		var gone = _sprites.Keys.ToHashSet();
		foreach (var figure in figures)
		{
			if ((figure.Standard is { } parts ? Find(parts.Pole, PharaohFiles.General) : Find(figure.Image, $"Data/{figure.Archive}.sg3")) is not { } image) continue;
			gone.Remove(figure.Id);
			if (!_sprites.TryGetValue(figure.Id, out var sprite))
			{
				sprite = new Sprite2D { Centered = false };
				_sprites[figure.Id] = sprite;
				AddChild(sprite);
			}
			sprite.Texture  = image.Texture;
			sprite.Offset   = Foot - image.Foot;
			sprite.Position = terrain.CenterOf(new Vector2(figure.X, figure.Y)) + Vector2.Up * (figure.Layers * LayerHeight + figure.Height);
			if (figure.Blocks is { } blocks) // drawn up there, but after the blocks
			{
				var ground = terrain.CenterOf(new Vector2(figure.X, figure.Y));
				float front = Mathf.Max(ground.Y, terrain.CenterOf(new Vector2(blocks.X, blocks.Y)).Y + 1);
				sprite.Offset  += Vector2.Up * (figure.Layers * LayerHeight + figure.Height + front - ground.Y);
				sprite.Position = new Vector2(ground.X, front);
			}
			if (figure.Perch is { } perch) // after what it stands on
			{
				sprite.Position = terrain.CenterOf(new Vector2(figure.X, figure.Y)) + Vector2.Down;
				sprite.Offset   = CityAnimations.SingleCell + new Vector2(perch.X, perch.Y) - image.Foot + Vector2.Up;
			}
			sprite.ZIndex   = figure.Height > 0 ? 1 : 0; // on a bridge, over everything
			if (figure.Standard is { Flag: 0 }) sprite.Offset = new Vector2(-image.Texture.GetWidth() / 2, sprite.Offset.Y); // only an emblem, over a ship
			if (figure.Standard is { } standard) ShowStandard(sprite, standard);
			else ShowCart(sprite, figure.Cart, image.Foot);
			sprite.Modulate = ColorOf(figure.Company);
			if (figure.Company != 0) _companies[figure.Id] = figure.Company;
			else _companies.Remove(figure.Id);
		}
		foreach (int id in gone)
		{
			_sprites[id].QueueFree();
			_sprites.Remove(id);
			_companies.Remove(id);
		}
	}

	/// <summary>Horses have their place from the image of the chariot, and carts from the ground.</summary>
	private void ShowCart(Sprite2D figure, VisibleCart? cart, Vector2I foot)
	{
		var sprite = figure.GetChildCount() > 0 ? figure.GetChild<Sprite2D>(0) : null;
		if (cart is not { } shown || Find(shown.Image, $"Data/{shown.Archive}.sg3") is not { } image)
		{
			sprite?.Hide();
			return;
		}
		if (sprite == null) figure.AddChild(sprite = new Sprite2D { Centered = false });
		sprite.Texture          = image.Texture;
		sprite.Offset           = Foot - (shown.IsHarnessed ? foot : image.Foot);
		sprite.Position         = new Vector2(shown.X, shown.Y);
		sprite.ShowBehindParent = shown.IsBehind;
		sprite.Show();
	}

	/// <summary>The badge over the pole, and the flag and the emblem one on top of the other above it.</summary>
	private void ShowStandard(Sprite2D pole, VisibleStandard standard)
	{
		(int Image, bool IsAbove)[] parts = [(standard.Badge, false), (standard.Flag, true), (standard.Emblem, true)];
		float above = 0;
		for (int i = 0; i < parts.Length; i++)
		{
			if (pole.GetChildCount() <= i) pole.AddChild(new Sprite2D { Centered = false });
			pole.GetChild<Sprite2D>(i).Visible = parts[i].Image > 0;
			if (parts[i].Image == 0 || Find(parts[i].Image, PharaohFiles.General) is not { } image) continue;
			if (parts[i].IsAbove) above += image.Texture.GetHeight();
			var sprite     = pole.GetChild<Sprite2D>(i);
			sprite.Texture = image.Texture;
			sprite.Offset  = pole.Offset + Vector2.Up * above;
		}
	}

	private (ImageTexture Texture, Vector2I Foot)? Find(int index, string archive = Archive)
	{
		if (!_images.TryGetValue((archive, index), out var image)) _images[(archive, index)] = image = SGImageLoader.LoadSprite(archive, index);
		return image;
	}
}
