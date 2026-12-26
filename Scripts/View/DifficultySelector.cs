using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Arrows that change the difficulty level, which applies to the whole game.</summary>
public partial class DifficultySelector : Control
{
	/// <summary>The player chose another level.</summary>
	public event Action Changed;

	public override void _Ready()
	{
		GetNode<BaseButton>("%Up").Pressed   += () => Change(1);
		GetNode<BaseButton>("%Down").Pressed += () => Change(-1);
		ShowLevel();
	}

	private void Change(int step)
	{
		SettingsManager.Instance.Difficulty += step;
		SettingsManager.Instance.SaveSettings();
		ShowLevel();
		Changed?.Invoke();
	}

	private void ShowLevel() =>
		GetNode<Label>("%Level").Text =
			$"{GameText.Get(44, 216, "Difficulty Level")} {Difficulty.Name(SettingsManager.Instance.Difficulty)}";
}
