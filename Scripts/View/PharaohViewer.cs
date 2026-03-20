using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

public partial class PharaohViewer : Control
{
	private OptionButton _fileDropdown;
	private SpinBox _spriteIndexInput;
	private TextureRect _spriteDisplay;
	private Label _infoLabel;

	private Dictionary<string, string> _assetsMap = new Dictionary<string, string>();
	private SGFile _currentSgFile;
	private DataBuffer _current555Buffer;

	public override void _Ready()
	{
		_fileDropdown = GetNode<OptionButton>("%FileDropdown");
		_spriteIndexInput = GetNode<SpinBox>("%SpriteIndex");
		_spriteDisplay = GetNode<TextureRect>("%SpriteDisplay");
		_infoLabel = GetNode<Label>("%InfoLabel");

		string resIniPath = "res://Data/assets.ini";
		GD.Print($"Tentando carregar .ini de: {resIniPath}");

		LoadAssetsMap(resIniPath);

		_fileDropdown.ItemSelected += OnFileSelected;
		_spriteIndexInput.ValueChanged += (val) => LoadSprite((int)val);
	}

	private void LoadAssetsMap(string path)
	{
		var config = new ConfigFile();
		Error err = config.Load(path);
		if (err != Error.Ok)
		{
			GD.PrintErr($"Não foi possível carregar o arquivo .ini em: {path}. Erro Godot: {err}");
			return;
		}

		if (!config.HasSection("Graphics"))
		{
			GD.PrintErr("Seção [Graphics] não encontrada no assets.ini");
			return;
		}

		foreach (string key in config.GetSectionKeys("Graphics"))
		{
			string filePath = config.GetValue("Graphics", key).ToString();
			string absolutePath = ProjectSettings.GlobalizePath("res://" + filePath);
			if (filePath.StartsWith("/")) absolutePath = filePath;

			_assetsMap[key] = absolutePath;
			_fileDropdown.AddItem(key);
		}

		GD.Print($"SUCESSO: Carregados {_assetsMap.Count} arquivos de assets do .ini.");
	}

	private void OnFileSelected(long index)
	{
		string key = _fileDropdown.GetItemText((int)index);
		string sgPath = _assetsMap[key];
		string pixelPath = sgPath.Replace(".sg3", ".555").Replace(".sg2", ".555");

		try
		{
			_currentSgFile = SGFile.FromPath(sgPath);
			if (File.Exists(pixelPath))
			{
				_current555Buffer = new DataBuffer(File.ReadAllBytes(pixelPath));
			}
			else
			{
				_current555Buffer = null;
				GD.PrintErr($"Arquivo .555 não encontrado: {pixelPath}");
			}

			_spriteIndexInput.MaxValue = _currentSgFile.Images.Length - 1;
			_spriteIndexInput.Value = 0;
			LoadSprite(0);
		}
		catch (Exception e)
		{
			_infoLabel.Text = $"Erro ao carregar: {e.Message}";
			GD.PrintErr(e);
		}
	}

	private void LoadSprite(int index)
	{
		if (_currentSgFile == null || _current555Buffer == null || index >= _currentSgFile.Images.Length) return;

		try
		{
			var img = _currentSgFile.Images[index];
			if (img.Width <= 0 || img.Height <= 0)
			{
				_infoLabel.Text = $"Sprite {index}: Dimensões Zero";
				return;
			}

			img.LoadImageData(_current555Buffer);
			var sprite = img.Sprite;
			if (sprite == null) return;

			byte[] rgbaData = sprite.GetRGBAData();
			var image = Image.CreateFromData(sprite.Width, sprite.Height, false, Image.Format.Rgba8, rgbaData);
			var texture = ImageTexture.CreateFromImage(image);
			_spriteDisplay.Texture = texture;

			_infoLabel.Text = $"Sprite {index}: {img.Width}x{img.Height} (Type: {img.Type})";
		}
		catch (Exception e)
		{
			_infoLabel.Text = $"Erro no sprite {index}: {e.Message}";
			GD.PrintErr(e);
		}
	}
}
