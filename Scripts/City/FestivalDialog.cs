using System;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses the god and the size of a festival, and orders it.</summary>
public partial class FestivalDialog : Control
{
	private const int Texts = 58, FirstTitle = 25, FirstSize = 31;
	private const int Tips = 68, ArrangeTip = 115, CancelTip = 116, FirstGodTip = 117;
	private const int FrameWidth = 4;

	/// <summary>The festival was ordered.</summary>
	public event Action Ordered;

	/// <summary>How the gods the city does not know look.</summary>
	[Export] public Material Unknown { get; set; }

	private Festivals _festivals;

	public void Open(CityLife life)
	{
		_festivals = life.Festivals;
		var known = life.Worship.Select(god => god.Role != 0).ToArray();
		if (!known.ElementAtOrDefault(_festivals.ChosenGod)) _festivals.ChosenGod = Math.Max(0, Array.IndexOf(known, true));

		var gods = GetNode("%Gods").GetChildren().Cast<TextureButton>().ToArray();
		for (int i = 0; i < gods.Length; i++)
		{
			int god = i;
			gods[i].TooltipText = GameText.Get(Tips, FirstGodTip + i, string.Empty);
			gods[i].Disabled    = !known[i];
			gods[i].Material    = known[i] ? null : Unknown;
			gods[i].SetPressedNoSignal(i == _festivals.ChosenGod);
			gods[i].Pressed += () =>
			{
				_festivals.ChosenGod = god;
				Refresh();
			};
		}
		foreach (var size in new[] { FestivalSize.Common, FestivalSize.Lavish, FestivalSize.Grand })
		{
			var button = GetNode<Button>($"%{size}");
			string beer = size == FestivalSize.Grand ? $"    {_festivals.Beer}  {GameText.Get(23, 15, "Beer")}" : string.Empty;
			button.Text     = $"{NameOf(size)}  {Numbers.Of(_festivals.CostOf(size))} {GameText.Get(8, 1, "Deben")}{beer}";
			button.Disabled = size == FestivalSize.Grand && !_festivals.HasBeer;
			button.Pressed += () =>
			{
				_festivals.ChosenSize = size;
				Refresh();
			};
		}

		var cancel = GetNode<BaseButton>("%Cancel");
		cancel.TooltipText = GameText.Get(Tips, CancelTip, string.Empty);
		cancel.Pressed    += QueueFree;
		var accept = GetNode<BaseButton>("%Accept");
		accept.TooltipText = GameText.Get(Tips, ArrangeTip, string.Empty);
		accept.Pressed    += () =>
		{
			if (_festivals.Order()) Ordered?.Invoke();
			QueueFree();
		};
		Refresh();
	}

	private void Refresh()
	{
		GetNode<Label>("%Title").Text = GameText.Get(Texts, FirstTitle + _festivals.ChosenGod, string.Empty);
		var chosen = GetNode("%Gods").GetChild<Control>(_festivals.ChosenGod);
		GetNode<Control>("%Frame").Position = GetNode<Control>("%Gods").Position + chosen.Position - new Vector2(FrameWidth, FrameWidth);
		GetNode<Label>("%Size").Text  = NameOf(_festivals.ChosenSize);
	}

	private static string NameOf(FestivalSize size) => GameText.Get(Texts, FirstSize + (int)size - 1, $"{size} festival");

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
