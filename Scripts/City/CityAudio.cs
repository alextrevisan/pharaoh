using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// What is heard in the city: its music, the background that goes with what is in view, the noises of places and those of
/// people and animals. Each sound comes from its cell, so Godot moves it with the view. A missing file is just silence.
/// </summary>
public partial class CityAudio : Node2D
{
	private const double SpotsPerSecond = 1; // the original tries its luck in each frame, so it went with the computer
	private const double CheckSeconds = 0.5;
	private const float FadeSeconds = 0.7f, FarVolume = 0.25f;
	private const float Everywhere = 100000; // only the side it comes from matters, not how far it is

	private readonly Dictionary<string, Task<AudioStream>> _files = new();
	private readonly Dictionary<string, AudioStreamPlayer2D> _playing = new();

	private CityLife _life;
	private CityTerrain _terrain;
	private CityCamera _camera;
	private CityMusic _music;
	private Func<int> _population;
	private AudioStreamPlayer _background;
	private string _backgroundFile;
	private Tween _fade;
	private double _untilCheck;
	private bool _isHushed;

	/// <summary>Nothing goes on in the city, so only its music is heard.</summary>
	public bool IsStill { get; set; }

	public void Start(CityLife life, CityTerrain terrain, CityCamera camera, CityMusic music, Func<int> population)
	{
		(_life, _terrain, _camera, _music, _population) = (life, terrain, camera, music, population);
		_background = GetNode<AudioStreamPlayer>("%Background");
		_life.Sounded += Hear;
	}

	public override void _Process(double delta)
	{
		if (_life == null) return;
		if (!IsStill && Random.Shared.NextDouble() < SpotsPerSecond * delta) HearSpot();
		_untilCheck -= delta;
		if (_untilCheck > 0) return;
		_untilCheck = CheckSeconds;
		KeepMusic();
		KeepBackground();
	}

	private void KeepMusic()
	{
		_music.IsShuffled = SettingsManager.Instance.ShufflesMusic;
		if (_music.Alarm(_life.IsInvaded) is { } alarm) SoundManager.Instance.PlayMusic(alarm, false);
		else if (!SoundManager.Instance.HasMusic && !SoundManager.Instance.IsSpeaking && SettingsManager.Instance.Sound.Get(SoundChannel.Music).On
			&& _music.Next(Time.GetTicksMsec() / 1000.0, _population()) is { } next) SoundManager.Instance.PlayMusic(next, false);
	}

	private async void KeepBackground()
	{
		if (IsStill != _isHushed)
		{
			_isHushed = IsStill;
			FadeBackground(IsStill ? 0 : 1);
		}
		if (IsStill) return;
		var middle = _terrain.CellAt(_camera.View.GetCenter());
		string file = _life.View.BackgroundAt(middle.X, middle.Y);
		if (file == _backgroundFile) return;
		_backgroundFile = file;
		var stream = file == null ? null : await Read(file);
		if (!IsInstanceValid(this) || _backgroundFile != file) return;
		if (stream is AudioStreamMP3 mp3) mp3.Loop = true;
		_background.Stop();
		_background.Stream = stream;
		if (stream == null) return;
		_background.VolumeLinear = 0;
		_background.Play();
		if (!_isHushed) FadeBackground(1);
	}

	private void FadeBackground(float volume)
	{
		_fade?.Kill();
		_fade = CreateTween();
		_fade.TweenProperty(_background, "volume_linear", volume, FadeSeconds);
	}

	/// <summary>Somewhere in view something may be heard.</summary>
	private void HearSpot()
	{
		var view = _camera.View;
		var cell = _terrain.CellAt(view.Position + view.Size * new Vector2(Random.Shared.NextSingle(), Random.Shared.NextSingle()));
		if (_life.View.SpotSoundAt(cell.X, cell.Y) is { } file) Play(file, _terrain.CenterOf(cell), SoundChannel.City);
	}

	private void Hear(CitySound sound)
	{
		var place = _terrain.CenterOf(new Vector2(sound.X, sound.Y));
		bool isInView = _camera.View.HasPoint(place);
		if (isInView || sound.CarriesFar) Play(sound.File, place, SoundChannel.Effects, isInView ? 1 : FarVolume);
	}

	/// <summary>A sound that does not come from the city.</summary>
	public void Play(string file)
	{
		if (file != null) Play(file, _camera.View.GetCenter(), SoundChannel.Effects);
	}

	/// <summary>One that is still being heard does not start again.</summary>
	private async void Play(string file, Vector2 place, SoundChannel channel, float volume = 1)
	{
		if (_playing.ContainsKey(file)) return;
		var player = new AudioStreamPlayer2D { Bus = channel.ToString(), Position = place, VolumeLinear = volume, MaxDistance = Everywhere, Attenuation = 0 };
		_playing[file] = player;
		AddChild(player);
		var stream = await Read(file);
		if (!IsInstanceValid(player)) return;
		if (stream == null)
		{
			Forget();
			return;
		}
		player.Stream = stream;
		player.Finished += Forget;
		player.Play();

		void Forget()
		{
			_playing.Remove(file);
			player.QueueFree();
		}
	}

	/// <summary>The disk may be slow, so nothing waits for it, and each file is read once.</summary>
	private Task<AudioStream> Read(string file)
	{
		if (!_files.TryGetValue(file, out var reading)) _files[file] = reading = Errands.Run(() => SoundFile.Load(file));
		return reading;
	}
}
