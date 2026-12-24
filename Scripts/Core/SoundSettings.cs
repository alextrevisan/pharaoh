using System;

namespace pharaoh.Scripts.Core;

/// <summary>The kinds of sound in the game. Each has a bus of the same name in default_bus_layout.tres.</summary>
public enum SoundChannel { Music, Speech, Effects, City }

/// <summary>A channel, on or off, with a volume from 0 to 100.</summary>
public class ChannelSettings
{
	private int _volume = 100;

	public bool On { get; set; } = true;
	public int Volume { get => _volume; set => _volume = Math.Clamp(value, 0, 100); }
}

/// <summary>Sound options, stored in settings.json.</summary>
public class SoundSettings
{
	// Original default: the music starts a little lower.
	public ChannelSettings Music   { get; set; } = new() { Volume = 80 };
	public ChannelSettings Speech  { get; set; } = new();
	public ChannelSettings Effects { get; set; } = new();
	public ChannelSettings City    { get; set; } = new();

	public ChannelSettings Get(SoundChannel channel) => channel switch
	{
		SoundChannel.Music   => Music,
		SoundChannel.Speech  => Speech,
		SoundChannel.Effects => Effects,
		_                    => City,
	};
}
