using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Speed of the game and of map scrolling. Cancel goes back to what it was.</summary>
public partial class SpeedOptions : Control
{
	private const int TextSection = 45;

	private static SettingsManager Settings => SettingsManager.Instance;

	private readonly int _gameSpeed = Settings.GameSpeed, _scrollSpeed = Settings.ScrollSpeed;

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text   = GameText.Get(TextSection, 0, "Speed options");
		GetNode<Button>("%Ok").Text     = GameText.Get(TextSection, 4, "OK");
		GetNode<Button>("%Cancel").Text = GameText.Get(TextSection, 1, "Cancel");
		SetUpRow("%Game", 2, "Game speed", () => Settings.GameSpeed, value => Settings.GameSpeed = value);
		SetUpRow("%Scroll", 3, "Scroll speed", () => Settings.ScrollSpeed, value => Settings.ScrollSpeed = value);

		GetNode<Button>("%Ok").Pressed     += () => { Settings.SaveSettings(); QueueFree(); };
		GetNode<Button>("%Cancel").Pressed += Cancel;
	}

	private void SetUpRow(string path, int text, string fallback, Func<int> get, Action<int> set)
	{
		var row   = GetNode(path);
		var value = row.GetNode<Label>("Value");
		row.GetNode<Label>("Name").Text = GameText.Get(TextSection, text, fallback);
		value.Text = $"{get()}%";
		void Change(int step) { set(get() + step); value.Text = $"{get()}%"; }
		row.GetNode<BaseButton>("Down").Pressed += () => Change(-GameSpeed.Interval);
		row.GetNode<BaseButton>("Up").Pressed   += () => Change(GameSpeed.Interval);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		Cancel();
	}

	private void Cancel()
	{
		(Settings.GameSpeed, Settings.ScrollSpeed) = (_gameSpeed, _scrollSpeed);
		QueueFree();
	}
}
