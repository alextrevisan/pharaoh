using Godot;
using System;
using System.IO;
using System.Collections.Generic;

public partial class BitmapFontImporter : Control
{
    [Export] private OptionButton FileDropdown { get; set; }
    [Export] private Button RefreshButton { get; set; }
    [Export] private Label CharsetLabel { get; set; }
    [Export] private SpinBox FontSizeSpinBox { get; set; }
    [Export] private SpinBox BaselineSpinBox { get; set; }
    [Export] private TextureRect PreviewTextureRect { get; set; }
    [Export] private TextEdit TextEdit { get; set; }
    [Export] private Label PreviewLabel { get; set; }
    [Export] private Button CreateButton { get; set; }
    [Export] private Button ExportButton { get; set; }
    [Export] private Label StatusLabel { get; set; }
    [Export] private Button CloseButton { get; set; }

    private const string FONTS_PATH = "res://Assets/Fonts";
    
    private ImageTexture _currentTexture;
    private FontFile _currentFont;
    private string _currentCharset;
    
    private readonly Dictionary<int, string> _fontFiles = new()
    {
        { 0, "font_texture_0.png" },
        { 1, "font_texture_1.png" },
        { 2, "font_texture_2.png" },
        { 3, "font_texture_3.png" },
        { 4, "font_texture_4.png" },
        { 5, "font_texture_5.png" },
        { 6, "font_texture_6.png" },
        { 7, "font_texture_7.png" },
        { 8, "font_texture_8.png" },
        { 9, "font_texture_9.png" },
        { 10, "font_texture_10.png" },
        { 11, "font_texture_11.png" }
    };

    public override void _Ready()
    {
        RefreshButton.Pressed += OnRefreshPressed;
        FileDropdown.ItemSelected += OnFileSelected;
        CreateButton.Pressed += OnCreatePressed;
        ExportButton.Pressed += OnExportPressed;
        CloseButton.Pressed += OnClosePressed;
        FontSizeSpinBox.ValueChanged += _ => UpdatePreview();
        BaselineSpinBox.ValueChanged += _ => UpdatePreview();
        TextEdit.TextChanged += () => UpdatePreview();

        PopulateFileDropdown();
    }

    private void PopulateFileDropdown()
    {
        FileDropdown.Clear();

        string fontsPath = ProjectSettings.GlobalizePath(FONTS_PATH);
        GD.Print($"Checking fonts path: {fontsPath}");
        
        if (!Directory.Exists(fontsPath))
        {
            StatusLabel.Text = "Fonts directory not found";
            GD.PrintErr($"Fonts directory not found: {fontsPath}");
            return;
        }

        int selectedIndex = 0;
        foreach (var kvp in _fontFiles)
        {
            string filePath = $"{FONTS_PATH}/{kvp.Value}";
            string globalPath = ProjectSettings.GlobalizePath(filePath);
            GD.Print($"Checking file: {filePath} -> {globalPath} exists={File.Exists(globalPath)}");
            
            if (File.Exists(globalPath))
            {
                string charset = kvp.Key < 2 ? "Base (80 chars)" : "Extended (134 chars)";
                FileDropdown.AddItem($"Font {kvp.Key} - {charset}", kvp.Key);
                selectedIndex = kvp.Key;
            }
        }

        if (FileDropdown.ItemCount > 0)
        {
            FileDropdown.Select(0);
            OnFileSelected(0);
        }
        else
        {
            StatusLabel.Text = "No font textures found. Export first!";
        }
    }

    private void OnRefreshPressed()
    {
        PopulateFileDropdown();
    }

    private void OnFileSelected(long index)
    {
        if (!_fontFiles.ContainsKey((int)index))
            return;

        string fileName = _fontFiles[(int)index];
        string filePath = $"{FONTS_PATH}/{fileName}";
        string globalPath = ProjectSettings.GlobalizePath(filePath);

        if (!File.Exists(globalPath))
        {
            StatusLabel.Text = $"File not found: {fileName}";
            GD.PrintErr($"Font texture file not found: {globalPath}");
            return;
        }

        // Load as Image directly instead of Texture2D
        var image = Image.LoadFromFile(globalPath);
        if (image == null)
        {
            StatusLabel.Text = $"Failed to load image: {fileName}";
            GD.PrintErr($"Failed to load image: {globalPath}");
            return;
        }

        _currentTexture = ImageTexture.CreateFromImage(image);
        PreviewTextureRect.Texture = _currentTexture;

        // Set charset based on font index
        _currentCharset = index < 2 ? pharaoh.Scripts.Core.PharaohFont.BasicCharacters : pharaoh.Scripts.Core.PharaohFont.AllCharacters;
        CharsetLabel.Text = $"Charset: {(_currentCharset == pharaoh.Scripts.Core.PharaohFont.BasicCharacters ? "Base (80 chars)" : "Extended (134 chars)")}";

        StatusLabel.Text = $"Loaded: {fileName} ({image.GetWidth()}x{image.GetHeight()})";
        GD.Print($"Loaded font texture: {fileName} size={image.GetWidth()}x{image.GetHeight()}");

        // Auto-create font
        OnCreatePressed();
    }

    private void OnCreatePressed()
    {
        if (_currentTexture == null)
        {
            StatusLabel.Text = "No texture loaded";
            return;
        }

        int fontSize = (int)FontSizeSpinBox.Value;
        int baseline = (int)BaselineSpinBox.Value;

        _currentFont = CreateFontFromAtlas(_currentTexture, _currentCharset, fontSize, baseline);

        if (_currentFont != null)
        {
            StatusLabel.Text = "FontFile created successfully!";
            GD.Print("FontFile created with bitmap atlas");
            UpdatePreview();
        }
        else
        {
            StatusLabel.Text = "Error creating FontFile";
        }
    }

    private FontFile CreateFontFromAtlas(ImageTexture texture, string charset, int fontSize, int baseline)
    {
        var font = new FontFile();
        var image = texture.GetImage();
        Vector2I size = new Vector2I(fontSize, 0);

        GD.Print($"Creating FontFile: charset={charset.Length}, texture={image.GetWidth()}x{image.GetHeight()}, fontSize={fontSize}, baseline={baseline}");

        // Set the atlas texture at index 0
        font.SetTextureImage(0, size, 0, image);

        // Detect glyph boundaries
        var glyphRects = DetectGlyphRects(image, charset.Length);

        GD.Print($"Detected {glyphRects.Count} glyphs, expected {charset.Length}");

        if (glyphRects.Count != charset.Length)
        {
            GD.PrintErr($"Glyph count mismatch: detected {glyphRects.Count}, expected {charset.Length}");
        }

        // Set up each glyph
        int glyphsSet = 0;
        for (int i = 0; i < charset.Length; i++)
        {
            char c = charset[i];
            int unicode = (int)c;

            if (i < glyphRects.Count)
            {
                var rect = glyphRects[i];

                // Set glyph metrics
                font.SetGlyphAdvance(0, fontSize, unicode, new Vector2(rect.Size.X, 0));
                font.SetGlyphOffset(0, size, unicode, new Vector2(0, -rect.Size.Y + baseline));
                font.SetGlyphSize(0, size, unicode, new Vector2(rect.Size.X, rect.Size.Y));
                font.SetGlyphTextureIdx(0, size, unicode, 0);
                font.SetGlyphUVRect(0, size, unicode, rect);
                glyphsSet++;
            }
            else
            {
                GD.PrintErr($"Missing glyph for char '{c}' (U+{(int)c:X4}) at index {i}");
            }
        }

        // Space fallback
        if (!font.HasChar(' '))
        {
            font.SetGlyphAdvance(0, fontSize, ' ', new Vector2(fontSize / 2, 0));
        }

        GD.Print($"FontFile created: {glyphsSet}/{charset.Length} glyphs set, texture {image.GetWidth()}x{image.GetHeight()}");
        return font;
    }

    private List<Rect2> DetectGlyphRects(Image image, int expectedCount)
    {
        var rects = new List<Rect2>();
        int width = image.GetWidth();
        int height = image.GetHeight();

        int x = 0;
        while (x < width && rects.Count < expectedCount)
        {
            // Find start of glyph (non-empty column)
            int startX = -1;
            for (int testX = x; testX < width; testX++)
            {
                if (!IsColumnEmpty(image, testX, height))
                {
                    startX = testX;
                    break;
                }
            }

            if (startX == -1) break; // No more glyphs

            // Find end of glyph
            int endX = startX;
            for (int testX = startX; testX < width; testX++)
            {
                if (IsColumnEmpty(image, testX, height))
                {
                    break;
                }
                endX = testX;
            }

            int glyphWidth = endX - startX + 1;
            
            // Find top and bottom of glyph (for proper UV)
            int topY = 0, bottomY = height - 1;
            
            // Find top (first non-empty row in this glyph column range)
            for (int testY = 0; testY < height; testY++)
            {
                bool hasPixel = false;
                for (int testX = startX; testX <= endX; testX++)
                {
                    var color = image.GetPixel(testX, testY);
                    if (color.A > 0.01f)
                    {
                        hasPixel = true;
                        break;
                    }
                }
                if (hasPixel)
                {
                    topY = testY;
                    break;
                }
            }

            // Find bottom
            for (int testY = height - 1; testY >= 0; testY--)
            {
                bool hasPixel = false;
                for (int testX = startX; testX <= endX; testX++)
                {
                    var color = image.GetPixel(testX, testY);
                    if (color.A > 0.01f)
                    {
                        hasPixel = true;
                        break;
                    }
                }
                if (hasPixel)
                {
                    bottomY = testY;
                    break;
                }
            }

            int glyphHeight = bottomY - topY + 1;
            
            // Create rect (UV coordinates)
            var rect = new Rect2(startX, topY, glyphWidth, glyphHeight);
            rects.Add(rect);

            GD.Print($"Glyph {rects.Count-1}: x={startX}, y={topY}, w={glyphWidth}, h={glyphHeight}");

            // Move to next position (endX + 1 for padding)
            x = endX + 1;
        }

        return rects;
    }

    private bool IsColumnEmpty(Image image, int x, int height)
    {
        for (int y = 0; y < height; y++)
        {
            var color = image.GetPixel(x, y);
            if (color.A > 0.01f) // Non-transparent
            {
                return false;
            }
        }
        return true;
    }

    private void UpdatePreview()
    {
        if (_currentFont == null)
        {
            PreviewLabel.Text = "Create FontFile first";
            return;
        }

        string previewText = TextEdit.Text;
        
        PreviewLabel.Text = previewText;
        PreviewLabel.RemoveThemeFontOverride("font");
        PreviewLabel.AddThemeFontOverride("font", _currentFont);
        
        GD.Print($"Preview updated: text='{previewText.Substring(0, Math.Min(20, previewText.Length))}...' font={_currentFont}");
    }

    private void OnExportPressed()
    {
        if (_currentFont == null)
        {
            StatusLabel.Text = "Create FontFile first";
            return;
        }

        try
        {
            string exportPath = ProjectSettings.GlobalizePath(FONTS_PATH);
            if (!Directory.Exists(exportPath))
            {
                Directory.CreateDirectory(exportPath);
            }

            int fontIndex = FileDropdown.Selected;
            string fileName = $"font_{fontIndex}.tres";
            string filePath = $"{FONTS_PATH}/{fileName}";

            var err = ResourceSaver.Save(_currentFont, filePath);

            if (err == Error.Ok)
            {
                StatusLabel.Text = $"Exported: {fileName}";
                GD.Print($"FontFile exported: {filePath}");
            }
            else
            {
                StatusLabel.Text = $"Error: {err}";
                GD.PrintErr($"Failed to export: {err}");
            }
        }
        catch (Exception e)
        {
            StatusLabel.Text = $"Error: {e.Message}";
            GD.PrintErr($"Exception exporting: {e.Message}");
        }
    }

    private void OnClosePressed()
    {
        GetTree().ChangeSceneToFile("res://Scenes/pharaoh_viewer.tscn");
    }
}
