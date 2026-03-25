using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using System.Text.Json;
using Pharaoh.Scripts.Core;

public partial class PharaohViewer : Control
{
	private OptionButton _fileDropdown;
	private GridContainer _spriteGrid;
	private Label _infoLabel;
	private Button _exportButton;

	private Dictionary<string, string> _assetsMap = new Dictionary<string, string>();
	private string _currentKey = "";

	public override void _Ready()
	{
		_fileDropdown = GetNode<OptionButton>("%FileDropdown");
		_spriteGrid = GetNode<GridContainer>("%SpriteGrid");
		_infoLabel = GetNode<Label>("%InfoLabel");
		_exportButton = GetNode<Button>("%ExportButton");

		string resIniPath = "res://Data/assets.ini";
		LoadAssetsMap(resIniPath);

		_fileDropdown.ItemSelected += OnFileSelected;
		_exportButton.Pressed += OnExportPressed;
	}

	private void LoadAssetsMap(string path)
	{
		var config = new ConfigFile();
		if (config.Load(path) != Error.Ok) return;

		foreach (string key in config.GetSectionKeys("Graphics"))
		{
			string filePath = config.GetValue("Graphics", key).ToString();
			_assetsMap[key] = filePath;
			_fileDropdown.AddItem(key);
		}
	}

	private void OnFileSelected(long index)
	{
		_currentKey = _fileDropdown.GetItemText((int)index);
		string sgPath = _assetsMap[_currentKey];

		// Limpar o grid anterior
		foreach (Node child in _spriteGrid.GetChildren())
		{
			child.QueueFree();
		}

		// Limpar cache do SGImageLoader para o arquivo anterior
		SGImageLoader.ClearCache();

		DisplayAllSprites(sgPath);
	}

	private async void DisplayAllSprites(string sgPath)
	{
		if (string.IsNullOrEmpty(sgPath)) return;

		_infoLabel.Text = $"Carregando sprites de {Path.GetFileName(sgPath)}...";

		int loadedCount = 0;
		int batchSize = 100;

		// Usar o método LoadAllImages do SGImageLoader
		var textures = SGImageLoader.LoadAllImages(sgPath);

		_infoLabel.Text = $"Carregados {textures.Count} sprites, exibindo...";

		foreach (var kvp in textures)
		{
			int i = kvp.Key;
			var texture = kvp.Value;

			if (texture == null) continue;

			try
			{
				var tr = new TextureRect
				{
					Texture = texture,
					StretchMode = TextureRect.StretchModeEnum.KeepCentered,
					CustomMinimumSize = new Vector2(100, 100),
					TooltipText = $"Index: {i}\nSize: {texture.GetImage().GetWidth()}x{texture.GetImage().GetHeight()}"
				};

				_spriteGrid.AddChild(tr);
				loadedCount++;

				if (loadedCount % batchSize == 0)
				{
					_infoLabel.Text = $"Exibidos {loadedCount} / {textures.Count} sprites...";
					await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				}
			}
			catch (Exception ex)
			{
				GD.PrintErr($"Erro ao exibir sprite {i}: {ex.Message}");
			}
		}

		_infoLabel.Text = $"Total: {loadedCount} sprites exibidos de {Path.GetFileName(sgPath)}.";
	}

	private async void OnExportPressed()
	{
		if (_assetsMap.Count == 0)
		{
			_infoLabel.Text = "Nenhum asset carregado no mapa!";
			return;
		}

		_exportButton.Disabled = true;
		int totalFiles = _assetsMap.Count;
		int currentFileIndex = 0;

		// Limpar cache antes de começar
		SGImageLoader.ClearCache();

		foreach (var entry in _assetsMap)
		{
			string key = entry.Key;
			string sgPath = entry.Value;
			currentFileIndex++;

			_infoLabel.Text = $"[{currentFileIndex}/{totalFiles}] Processando {key}...";
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

			try
			{
				string exportDir = ProjectSettings.GlobalizePath("res://Assets/Original/" + key);
				Directory.CreateDirectory(exportDir);

				var metadataList = new List<object>();

				// Usar o método LoadAllImages do SGImageLoader
				var textures = SGImageLoader.LoadAllImages(sgPath);

				foreach (var kvp in textures)
				{
					int i = kvp.Key;
					var texture = kvp.Value;
					var image = texture.GetImage();

					string fileName = $"{i}.png";
					image.SavePng(Path.Combine(exportDir, fileName));

					metadataList.Add(new
					{
						Index = i,
						Width = image.GetWidth(),
						Height = image.GetHeight(),
						Type = 0, // Tipo não disponível no SGImageLoader
						File = fileName
					});

					if (i % 100 == 0)
					{
						_infoLabel.Text = $"[{currentFileIndex}/{totalFiles}] {key}: {i}/{textures.Count}";
						await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
					}
				}

				string json = JsonSerializer.Serialize(metadataList, new JsonSerializerOptions { WriteIndented = true });
				File.WriteAllText(Path.Combine(exportDir, "metadata.json"), json);
			}
			catch (Exception ex)
			{
				GD.PrintErr($"Erro ao exportar {key}: {ex.Message}\n{ex.StackTrace}");
			}
		}

		_exportButton.Disabled = false;
		_infoLabel.Text = "Exportação de TODOS os assets concluída!";
	}
}
