using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using System.Text.Json;

public partial class PharaohViewer : Control
{
	private OptionButton _fileDropdown;
	private GridContainer _spriteGrid;
	private Label _infoLabel;
	private Button _exportButton;

	private Dictionary<string, string> _assetsMap = new Dictionary<string, string>();
	private string _currentKey = "";
	private SGFile _currentSgFile;
	private DataBuffer _current555Buffer;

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
			_assetsMap[key] = ProjectSettings.GlobalizePath("res://" + filePath);
			_fileDropdown.AddItem(key);
		}
	}

	private void OnFileSelected(long index)
	{
		_currentKey = _fileDropdown.GetItemText((int)index);
		string sgPath = _assetsMap[_currentKey];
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
		int batchSize = 100;

		for (int i = 0; i < totalCount; i++)
		{
			var img = _currentSgFile.Images[i];
			if (img == null || img.Width <= 0 || img.Height <= 0) continue;

			try
			{
				// Verificar se precisa de buffer externo
				DataBuffer externalBuffer = null;
				
				if (img.IsExtern() && img.BitmapId >= 0 && img.BitmapId < _currentSgFile.Bitmaps.Length)
				{
					var bitmap = _currentSgFile.Bitmaps[img.BitmapId];
					if (!string.IsNullOrEmpty(bitmap.Filename))
					{
						// Construir caminho do arquivo externo
						string baseDir = Path.GetDirectoryName(_assetsMap[_currentKey]);
						string externFilename = bitmap.Filename.Replace(".sg3", ".555");
						string extern555Path = Path.Combine(baseDir, externFilename);
						
						if (File.Exists(extern555Path))
						{
							externalBuffer = new DataBuffer(File.ReadAllBytes(extern555Path));
							GD.Print($"Imagem {i}: carregando dados externos de {externFilename}");
						}
						else
						{
							GD.PrintErr($"Imagem {i}: arquivo externo não encontrado {extern555Path}");
						}
					}
				}
				
				img.LoadImageData(_current555Buffer, externalBuffer);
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

				if (loadedCount % batchSize == 0)
				{
					_infoLabel.Text = $"Carregados {loadedCount} / {totalCount} sprites...";
					await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				}
			}
			catch (Exception ex)
			{
				GD.PrintErr($"Erro no sprite {i}: {ex.Message}\n{ex.StackTrace}");
			}
		}

		_infoLabel.Text = $"Total: {loadedCount} sprites carregados de {Path.GetFileName(_currentSgFile.Filename)}.";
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

		foreach (var entry in _assetsMap)
		{
			string key = entry.Key;
			string sgPath = entry.Value;
			string pixelPath = sgPath.Replace(".sg3", ".555").Replace(".sg2", ".555");
			currentFileIndex++;

			if (!File.Exists(sgPath) || !File.Exists(pixelPath))
			{
				GD.PrintErr($"Arquivos não encontrados para {key}: {sgPath}");
				continue;
			}

			_infoLabel.Text = $"[{currentFileIndex}/{totalFiles}] Processando {key}...";
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

			try
			{
				var sg = SGFile.FromPath(sgPath);
				var mainData555 = new DataBuffer(File.ReadAllBytes(pixelPath));
				string baseDir = Path.GetDirectoryName(sgPath);

				string exportDir = ProjectSettings.GlobalizePath("res://Assets/Original/" + key);
				Directory.CreateDirectory(exportDir);

				var metadataList = new List<object>();
				int totalImages = sg.Images.Length;

				for (int i = 0; i < totalImages; i++)
				{
					var img = sg.Images[i];
					if (img == null || img.Width <= 0 || img.Height <= 0) continue;

					// Verificar se precisa de buffer externo
					DataBuffer externalBuffer = null;
					
					if (img.IsExtern() && img.BitmapId >= 0 && img.BitmapId < sg.Bitmaps.Length)
					{
						var bitmap = sg.Bitmaps[img.BitmapId];
						if (!string.IsNullOrEmpty(bitmap.Filename))
						{
							// Converter .bmp para .555
							string externFilename = bitmap.Filename;
							if (externFilename.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
							{
								externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
							}
							else if (externFilename.EndsWith(".sg3", StringComparison.OrdinalIgnoreCase))
							{
								externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
							}
							
							// Construir caminho correto - usar o diretório do SG3
							string extern555Path = Path.Combine(Path.GetDirectoryName(sgPath), externFilename);
							
							if (File.Exists(extern555Path))
							{
								externalBuffer = new DataBuffer(File.ReadAllBytes(extern555Path));
								GD.Print($"[{key}] Imagem {i}: usando dados externos de {externFilename}");
							}
							else
							{
								// Tentar no diretório Pharaoh/Data como fallback
								string fallbackPath = Path.Combine(ProjectSettings.GlobalizePath("res://Pharaoh/Data"), externFilename);
								if (File.Exists(fallbackPath))
								{
									externalBuffer = new DataBuffer(File.ReadAllBytes(fallbackPath));
									GD.Print($"[{key}] Imagem {i}: usando dados externos de {externFilename} (fallback)");
								}
								else
								{
									GD.PrintErr($"[{key}] Imagem {i}: arquivo externo não encontrado {extern555Path} nem {fallbackPath}");
								}
							}
						}
						else
						{
							// Bitmap sem filename - usar o próprio arquivo .555 como fallback
							GD.Print($"[{key}] Imagem {i}: Bitmap sem filename, usando arquivo principal (Flags[0]={img.Flags[0]})");
						}
					}

					try
					{
						img.LoadImageData(mainData555, externalBuffer);
					}
					catch (Exception loadEx)
					{
						GD.PrintErr($"[{key}] Imagem {i}: falhou ao carregar - {loadEx.Message}");
						continue;
					}
					
					var sprite = img.Sprite;
					if (sprite == null) continue;

					byte[] rgbaData = sprite.GetRGBAData();
					var godotImage = Image.CreateFromData(sprite.Width, sprite.Height, false, Image.Format.Rgba8, rgbaData);

					string fileName = $"{i}.png";
					godotImage.SavePng(Path.Combine(exportDir, fileName));

					metadataList.Add(new
					{
						Index = i,
						Width = img.Width,
						Height = img.Height,
						OffX = img.OffX,
						OffY = img.OffY,
						Type = img.Type,
						File = fileName
					});

					if (i % 100 == 0)
					{
						_infoLabel.Text = $"[{currentFileIndex}/{totalFiles}] {key}: {i}/{totalImages}";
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
