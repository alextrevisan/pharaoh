using System.Threading.Tasks;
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
	private string _musicFile, _speechFile; // those asked for, even if they are still being read
	private Tween _musicFade;

	public override void _Ready()
	{
		Instance = this;
		ProcessMode = ProcessModeEnum.Always;
		_music  = AddPlayer(SoundChannel.Music);
		_speech = AddPlayer(SoundChannel.Speech);
		_music.Finished += () => _musicFile = null;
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

	/// <summary>Music that starts again at its end, unless told otherwise. If it is already the one playing, it goes on without restarting.</summary>
	public async void PlayMusic(string file, bool loops = true)
	{
		if (_musicFile == file) return; // playing, or about to

		_musicFade?.Kill();
		_music.Stop();
		_music.VolumeLinear = 1;
		_musicFile = file;
		var stream = await Read(file);
		if (!IsInstanceValid(this) || _musicFile != file) return;
		if (stream == null)
		{
			_musicFile = null;
			return;
		}
		if (stream is AudioStreamMP3 mp3) mp3.Loop = loops;
		_music.Stream = stream;
		_music.Play();
	}

	/// <summary>There is music, even if it is still being read or held.</summary>
	public bool HasMusic => _musicFile != null;
	public bool IsSpeaking => _speech.Playing;

	/// <summary>Holds the music, or lets it go on from where it was.</summary>
	public void PauseMusic(bool paused) => _music.StreamPaused = paused;

	/// <summary>Fades the music out.</summary>
	public void FadeOutMusic()
	{
		_musicFile = null;
		_musicFade?.Kill();
		_musicFade = CreateTween();
		_musicFade.TweenProperty(_music, "volume_linear", 0f, FadeSeconds);
		_musicFade.TweenCallback(new Callable(_music, AudioStreamPlayer.MethodName.Stop));
	}

	/// <summary>Speech over everything: the music fades to make room for it, except when it is just someone in the street.</summary>
	public async void PlaySpeech(string file, bool silencesMusic = true)
	{
		StopSpeech();
		_speechFile = file;
		var stream = await Read(file);
		if (!IsInstanceValid(this) || _speechFile != file || stream == null) return;

		_speech.Stream = stream;
		if (silencesMusic) FadeOutMusic();
		_speech.Play();
	}

	/// <summary>Some of them are large and the disk may be slow, so the game goes on in the meantime.</summary>
	private static Task<AudioStream> Read(string file) => Errands.Run(() => SoundFile.Load(file));

	public void StopSpeech()
	{
		_speechFile = null;
		_speech.Stop();
	}

	private AudioStreamPlayer AddPlayer(SoundChannel channel)
	{
		var player = new AudioStreamPlayer { Name = channel.ToString(), Bus = channel.ToString() };
		AddChild(player);
		return player;
	}
}
