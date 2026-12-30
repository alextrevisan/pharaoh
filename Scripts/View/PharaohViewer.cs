using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using System.Text.Json;
using pharaoh.Scripts.Core;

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

		// Clear the previous grid
		foreach (Node child in _spriteGrid.GetChildren())
		{
			child.QueueFree();
		}

		// Clear the SGImageLoader cache for the previous file
		SGImageLoader.ClearCache();

		DisplayAllSprites(sgPath);
	}

	private async void DisplayAllSprites(string sgPath)
	{
		if (string.IsNullOrEmpty(sgPath)) return;

		_infoLabel.Text = $"Loading sprites from {Path.GetFileName(sgPath)}...";

		int loadedCount = 0;
		int batchSize = 100;

		// Use the LoadAllImages method of SGImageLoader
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
				GD.PrintErr($"Error showing sprite {i}: {ex.Message}");
			}
		}

		_infoLabel.Text = $"Total: {loadedCount} sprites shown from {Path.GetFileName(sgPath)}.";
	}

	private async void OnExportPressed()
	{
		if (_assetsMap.Count == 0)
		{
			_infoLabel.Text = "No asset loaded in the map!";
			return;
		}

		_exportButton.Disabled = true;
		int totalFiles = _assetsMap.Count;
		int currentFileIndex = 0;

		// Clear the cache before starting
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

				// Use the LoadAllImages method of SGImageLoader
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
						Type = 0, // Type not available in SGImageLoader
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
				GD.PrintErr($"Error exporting {key}: {ex.Message}\n{ex.StackTrace}");
			}
		}

		_exportButton.Disabled = false;
		_infoLabel.Text = "Export of ALL assets finished!";
	}
}
