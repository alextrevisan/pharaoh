using Godot;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Plays the original music and speech and applies the sound options. A missing file is just silence.
/// Button sounds do not go through here: they live in the theme (pharaoh_theme.tres) and play on the Effects bus.
/// </summary>
public partial class SoundManager : Node
{
	private const float FadeSeconds = 0.6f;

	public static SoundManager Instance { get; private set; }

	private AudioStreamPlayer _music;
	private AudioStreamPlayer _speech;
	private string _musicFile;
	private Tween _musicFade;

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
		_music  = AddPlayer(SoundChannel.Music);
		_speech = AddPlayer(SoundChannel.Speech);
		ApplySettings();
		GameFolder.ReadAhead();
	}

	/// <summary>Applies what is in <see cref="SettingsManager.Sound"/> to the buses.</summary>
	public void ApplySettings()
	{
		var settings = SettingsManager.Instance.Sound;
		foreach (var channel in System.Enum.GetValues<SoundChannel>())
		{
			int bus = AudioServer.GetBusIndex(channel.ToString());
			AudioServer.SetBusMute(bus, !settings.Get(channel).On);
			AudioServer.SetBusVolumeLinear(bus, settings.Get(channel).Volume / 100f);
		}
	}

	/// <summary>Looping music. If it is already the one playing, it goes on without restarting.</summary>
	public void PlayMusic(string file)
	{
		if (_musicFile == file && _music.Playing) return;

		_musicFade?.Kill();
		_music.Stop();
		_music.VolumeLinear = 1;
		_music.Stream = SoundFile.Load(file);
		_musicFile = file;
		if (_music.Stream is AudioStreamMP3 mp3) mp3.Loop = true;
		if (_music.Stream != null) _music.Play();
	}

	/// <summary>Fades the music out.</summary>
	public void FadeOutMusic()
	{
		_musicFile = null;
		_musicFade?.Kill();
		_musicFade = CreateTween();
		_musicFade.TweenProperty(_music, "volume_linear", 0f, FadeSeconds);
		_musicFade.TweenCallback(new Callable(_music, AudioStreamPlayer.MethodName.Stop));
	}

	/// <summary>Speech over everything: the music fades to make room for it.</summary>
	public void PlaySpeech(string file)
	{
		StopSpeech();
		_speech.Stream = SoundFile.Load(file);
		if (_speech.Stream == null) return;

		FadeOutMusic();
		_speech.Play();
	}

	public void StopSpeech() => _speech.Stop();

	private AudioStreamPlayer AddPlayer(SoundChannel channel)
	{
		var player = new AudioStreamPlayer { Name = channel.ToString(), Bus = channel.ToString() };
		AddChild(player);
		return player;
	}
}
