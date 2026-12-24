using System;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Sound options. Changes are heard immediately, and Cancel goes back to what it was.</summary>
public partial class SoundOptions : Control
{
	private const int TextSection = 46;

	// "Off" text of each channel in section 46; the next line is the "on" one.
	private static readonly (SoundChannel Channel, int Text, string Off, string On)[] Rows =
	[
		(SoundChannel.Music,   1, "Music is off",          "Music is on"),
		(SoundChannel.Speech,  3, "Speech is off",         "Speech is on"),
		(SoundChannel.Effects, 5, "Sound effects are off", "Sound effects are on"),
		(SoundChannel.City,    7, "City sounds are off",   "City sounds are on"),
	];

	private static SoundSettings Settings => SettingsManager.Instance.Sound;

	private Action _restore;

	public override void _Ready()
	{
		GetNode<Label>("%Title").Text       = GameText.Get(TextSection, 0, "Sound options");
		GetNode<Label>("%StateTitle").Text  = GameText.Get(TextSection, 10, "Current audio state");
		GetNode<Label>("%VolumeTitle").Text = GameText.Get(TextSection, 11, "Volume");
		GetNode<Button>("%Ok").Text         = GameText.Get(TextSection, 12, "OK");
		GetNode<Button>("%Cancel").Text     = GameText.Get(TextSection, 9, "Cancel");

		foreach (var row in Rows)
		{
			var node = GetNode($"%{row.Channel}");
			var channel = Settings.Get(row.Channel);
			bool on = channel.On;
			int volume = channel.Volume;
			_restore += () => { channel.On = on; channel.Volume = volume; };

			void Show()
			{
				node.GetNode<Button>("Toggle").Text = GameText.Get(TextSection, row.Text + (channel.On ? 1 : 0), channel.On ? row.On : row.Off);
				node.GetNode<Label>("Volume").Text = $"{channel.Volume}%";
				SoundManager.Instance.ApplySettings();
			}
			void Change(int step) { channel.Volume += step; Show(); }

			node.GetNode<Button>("Toggle").Pressed   += () => { channel.On = !channel.On; Show(); };
			node.GetNode<BaseButton>("Down").Pressed += () => Change(-1);
			node.GetNode<BaseButton>("Up").Pressed   += () => Change(1);
			Show();
		}

		GetNode<Button>("%Ok").Pressed     += () => { SettingsManager.Instance.SaveSettings(); QueueFree(); };
		GetNode<Button>("%Cancel").Pressed += Cancel;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled(); // otherwise it would also close the window below
		Cancel();
	}

	private void Cancel()
	{
		_restore();
		SoundManager.Instance.ApplySettings();
		QueueFree();
	}
}
