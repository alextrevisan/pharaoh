using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Changes the difficulty in the middle of a mission. A right click closes it.</summary>
public partial class DifficultyOptions : ClosableWindow
{
	public event Action Closed;

	private const int TextSection = 153, Title = 0, Hint = 8;

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text = GameText.Get(TextSection, Title, "Difficulty");
		GetNode<Label>("%Hint").Text  = GameText.Get(TextSection, Hint, "Right click to continue");
		GetNode<BaseButton>("%Up").Pressed   += () => Change(1);
		GetNode<BaseButton>("%Down").Pressed += () => Change(-1);
		ShowLevel();
	}

	private void Change(int step)
	{
		SettingsManager.Instance.Difficulty += step;
		ShowLevel();
	}

	private void ShowLevel() => GetNode<Label>("%Level").Text = Difficulty.Name(SettingsManager.Instance.Difficulty);

	protected override void OnRightClick()
	{
		SettingsManager.Instance.SaveSettings();
		Closed?.Invoke();
		QueueFree();
	}
}
