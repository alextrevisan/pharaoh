using Godot;
using System;
using System.IO;

public partial class FontExporter : Control
{
	[Export] private OptionButton FontSelectDropdown { get; set; }
	[Export] private Label PreviewLabel { get; set; }
	[Export] private Button ExportButton { get; set; }
	[Export] private Label StatusLabel { get; set; }
	[Export] private Button CloseButton { get; set; }

	private FontFile[] _fonts;
	private int _selectedFontIndex = -1;

	private const string EXPORT_PATH = "res://Assets/Fonts";

	public override void _Ready()
	{
		_fonts = pharaoh.Scripts.Core.PharaohFont.LoadAll();

		FontSelectDropdown.ItemSelected += OnFontSelected;
		ExportButton.Pressed += OnExportPressed;
		CloseButton.Pressed += OnClosePressed;


		PopulateFontDropdown();
		UpdatePreview();
	}

	private void PopulateFontDropdown()
	{
		FontSelectDropdown.Clear();


		int validFonts = 0;
		string[] fontNames = new string[]
		{
			"Font 0 (Base)",
			"Font 1 (Base)",
			"Font 2 (Extended)",
			"Font 3 (Extended)",
			"Font 4 (Extended)",
			"Font 5 (Extended)",
			"Font 6 (Extended)",
			"Font 7 (Extended)",
			"Font 8 (Extended)",
			"Font 9 (Extended)",
			"Font 10 (Extended)",
			"Font 11 (Extended)"
		};

		for (int i = 0; i < _fonts.Length; i++)
		{
			if (_fonts[i] != null)
			{
				FontSelectDropdown.AddItem(fontNames[i], i);
				validFonts++;
				GD.Print($"Font {i} loaded: {_fonts[i].GetTextureCount(0, new Vector2I(16, 0))} textures");
			}
			else
			{
				GD.PrintErr($"Font {i} is null");
			}
		}

		GD.Print($"Total valid fonts: {validFonts}");

		if (FontSelectDropdown.ItemCount > 0)
		{
			FontSelectDropdown.Select(0);
			_selectedFontIndex = 0;
		}
	}

	private void OnFontSelected(long index)
	{
		_selectedFontIndex = (int)index;
		UpdatePreview();
	}

	private void UpdatePreview()
	{
		if (_selectedFontIndex < 0 || _selectedFontIndex >= _fonts.Length)
		{
			PreviewLabel.Text = "Invalid font index";
			return;
		}

		var font = _fonts[_selectedFontIndex];
		if (font == null)
		{
			PreviewLabel.Text = "No font selected";
			GD.PrintErr($"Font at index {_selectedFontIndex} is null");
			return;
		}

		string previewText = "abcdefghijklmnopqrstuvwxyz\n" +
							"ABCDEFGHIJKLMNOPQRSTUVWXYZ\n" +
							"1234567890\n" +
							"!\"%*()-+=:;'?\\/,._";
		
		PreviewLabel.Text = previewText;
		PreviewLabel.AddThemeFontOverride("font", font);
		
		GD.Print($"Preview updated for font {_selectedFontIndex}");
	}

	private void OnExportPressed()
	{
		if (_selectedFontIndex < 0 || _selectedFontIndex >= _fonts.Length)
		{
			StatusLabel.Text = "Error: No font selected";
			return;
		}

		var font = _fonts[_selectedFontIndex];
		if (font == null)
		{
			StatusLabel.Text = "Error: Font is null";
			return;
		}

		ExportFont(font, _selectedFontIndex);
	}

	private void ExportFont(FontFile font, int fontIndex)
	{
		try
		{
			// Ensure export directory exists
			string exportPath = ProjectSettings.GlobalizePath(EXPORT_PATH);
			if (!Directory.Exists(exportPath))
			{
				Directory.CreateDirectory(exportPath);
			}

			string fontName = $"font_{fontIndex}";
			string resourcePath = $"{EXPORT_PATH}/{fontName}.tres";

			// Save the FontFile as a resource
			var err = ResourceSaver.Save(font, resourcePath);

			if (err == Error.Ok)
			{
				StatusLabel.Text = $"Exported: {fontName}.tres";
				GD.Print($"Font exported successfully: {resourcePath}");
			}
			else
			{
				StatusLabel.Text = $"Error: {err}";
				GD.PrintErr($"Failed to export font: {err}");
			}
		}
		catch (Exception e)
		{
			StatusLabel.Text = $"Error: {e.Message}";
			GD.PrintErr($"Exception exporting font: {e.Message}");
		}
	}

	private void OnClosePressed()
	{
		GetTree().ChangeSceneToFile("res://Scenes/pharaoh_viewer.tscn");
	}
}
