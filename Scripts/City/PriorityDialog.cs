using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses the place of a sector among those that get workers first. The right button leaves it as it is.</summary>
public partial class PriorityDialog : Control
{
	private const int Texts = 50, Title = 25, None = 26, Tips = 68, NoneTip = 94, LevelTip = 95;

	private static readonly Color Taken = new(0.35f, 0.35f, 0.35f);

	/// <summary>From 1 to 9, or 0 for none.</summary>
	public event Action<int> Chosen;

	public void Open(SavedCity city, Sector sector)
	{
		GetNode<Label>("%Title").Text = GameText.Get(Texts, Title, string.Empty);
		GetNode<Label>("%Hint").Text  = GameText.Get(13, 3, "Right-click to continue");
		// There are no gaps: the last place is after those that are taken.
		int others = Enumerable.Range(0, SavedCity.Sectors).Count(each => each != (int)sector && city.PriorityOf((Sector)each) > 0);
		var levels = GetNode("%Levels").GetChildren().Cast<Button>().ToArray();
		for (int i = 0; i < levels.Length; i++)
		{
			var number = levels[i].GetNode<Label>("Number");
			number.Text        = GameText.Get(Texts, None + 1 + i, $"{i + 1}").Trim();
			levels[i].Disabled = i > others;
			if (levels[i].Disabled) number.SelfModulate = Taken;
			SetUp(levels[i], i + 1, LevelTip);
		}
		var none = GetNode<Button>("%None");
		none.Text = GameText.Get(Texts, None, "No priority");
		SetUp(none, 0, NoneTip);

		void SetUp(Button button, int priority, int tip)
		{
			button.TooltipText = GameText.Get(Tips, tip, string.Empty);
			button.Pressed += () =>
			{
				Chosen?.Invoke(priority);
				QueueFree();
			};
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
