using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

public partial class PharaohViewer : Control
{
	private OptionButton _fileDropdown;
	private GridContainer _spriteGrid;
	private Label _infoLabel;

	private Dictionary<string, string> _assetsMap = new Dictionary<string, string>();
	private SGFile _currentSgFile;
	private DataBuffer _current555Buffer;

	public override void _Ready()
	{
		_fileDropdown = GetNode<OptionButton>("%FileDropdown");
		_spriteGrid = GetNode<GridContainer>("%SpriteGrid");
		_infoLabel = GetNode<Label>("%InfoLabel");

		string resIniPath = "res://Data/assets.ini";
		LoadAssetsMap(resIniPath);
		
		_fileDropdown.ItemSelected += OnFileSelected;
	}

	private void LoadAssetsMap(string path)
	{
		var config = new ConfigFile();
		if (config.Load(path) != Error.Ok) return;

		foreach (string key in config.GetSectionKeys("Graphics"))
		{
			string filePath = config.GetValue("Graphics", key).ToString();
			_assetsMap[key] = ProjectSettings.GlobalizePath("res://" + filePath);
			_fileDropdown.AddItem(key);
		}
	}

	private void OnFileSelected(long index)
	{
		string key = _fileDropdown.GetItemText((int)index);
		string sgPath = _assetsMap[key];
		string pixelPath = sgPath.Replace(".sg3", ".555").Replace(".sg2", ".555");

		// Limpar o grid anterior
		foreach (Node child in _spriteGrid.GetChildren())
		{
			child.QueueFree();
		}

		try
		{
			_currentSgFile = SGFile.FromPath(sgPath);
			if (File.Exists(pixelPath))
			{
				_current555Buffer = new DataBuffer(File.ReadAllBytes(pixelPath));
				DisplayAllSprites();
			}
			else
			{
				_infoLabel.Text = $"Arquivo .555 não encontrado: {pixelPath}";
			}
		}
		catch (Exception e)
		{
			_infoLabel.Text = $"Erro: {e.Message}";
			GD.PrintErr(e);
		}
	}

	private async void DisplayAllSprites()
	{
		if (_currentSgFile == null || _current555Buffer == null) return;

		int totalCount = _currentSgFile.Images.Length;
		_infoLabel.Text = $"Carregando {totalCount} sprites de {Path.GetFileName(_currentSgFile.Filename)}...";

		int loadedCount = 0;
		int batchSize = 100; // Carrega em lotes para não travar a UI

		for (int i = 0; i < totalCount; i++)
		{
			var img = _currentSgFile.Images[i];
			if (img.Width <= 0 || img.Height <= 0) continue;

			try
			{
				img.LoadImageData(_current555Buffer);
				var sprite = img.Sprite;
				if (sprite == null) continue;

				byte[] rgbaData = sprite.GetRGBAData();
				var godotImage = Image.CreateFromData(sprite.Width, sprite.Height, false, Image.Format.Rgba8, rgbaData);
				var texture = ImageTexture.CreateFromImage(godotImage);

				var tr = new TextureRect
				{
					Texture = texture,
					StretchMode = TextureRect.StretchModeEnum.KeepCentered,
					CustomMinimumSize = new Vector2(100, 100),
					TooltipText = $"Index: {i}\nSize: {img.Width}x{img.Height}\nOffset: {img.OffX},{img.OffY}"
				};

				_spriteGrid.AddChild(tr);
				loadedCount++;

				// A cada batchSize, espera um frame para manter a UI responsiva
				if (loadedCount % batchSize == 0)
				{
					_infoLabel.Text = $"Carregados {loadedCount} / {totalCount} sprites...";
					await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				}
			}
			catch (Exception ex)
			{
				GD.PrintErr($"Erro no sprite {i}: {ex.Message}");
			}
		}

		_infoLabel.Text = $"Total: {loadedCount} sprites carregados de {Path.GetFileName(_currentSgFile.Filename)}.";
	}
}
