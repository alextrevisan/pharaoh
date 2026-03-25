using Godot;
using System;
using System.IO;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

public partial class TestExtract899 : Node
{
    public override void _Ready()
    {
        GD.Print("=== Testando extração da imagem 899 do Expansion ===");
        
        string sgPath = ProjectSettings.GlobalizePath("res://Pharaoh/Data/Expansion.sg3");
        string data555Path = ProjectSettings.GlobalizePath("res://Pharaoh/Data/Expansion.555");
        
        if (!File.Exists(sgPath))
        {
            GD.PrintErr($"SG3 não encontrado: {sgPath}");
            return;
        }
        
        if (!File.Exists(data555Path))
        {
            GD.PrintErr($"555 não encontrado: {data555Path}");
            return;
        }
        
        try
        {
            var sg = SGFile.FromPath(sgPath);
            GD.Print($"SG carregado: {sg.Images.Length} imagens, {sg.Bitmaps.Length} bitmaps");
            
            if (899 >= sg.Images.Length)
            {
                GD.PrintErr($"Índice 899 fora do range (máx: {sg.Images.Length - 1})");
                return;
            }
            
            var img = sg.Images[899];
            GD.Print($"Imagem 899: {img.Width}x{img.Height}, Type={img.Type}, Offset={img.Offset}, Length={img.Length}, BitmapId={img.BitmapId}");
            GD.Print($"IsExtern: {img.IsExtern()}, Flags[0]={img.Flags[0]}");
            
            var data555 = new DataBuffer(File.ReadAllBytes(data555Path));
            
            try
            {
                img.LoadImageData(data555);
                GD.Print($"Dados carregados com sucesso!");
                
                if (img.Sprite != null)
                {
                    var sprite = img.Sprite;
                    GD.Print($"Sprite: {sprite.Width}x{sprite.Height}");
                    
                    byte[] rgbaData = sprite.GetRGBAData();
                    GD.Print($"RGBA data size: {rgbaData.Length} bytes");
                    
                    // Verificar se há pixels não-transparentes
                    int opaquePixels = 0;
                    for (int i = 0; i < rgbaData.Length; i += 4)
                    {
                        if (rgbaData[i + 3] > 0) // Alpha > 0
                        {
                            opaquePixels++;
                        }
                    }
                    GD.Print($"Pixels opacos: {opaquePixels} de {sprite.Width * sprite.Height}");
                    
                    // Salvar como PNG para verificação
                    var godotImage = Image.CreateFromData(sprite.Width, sprite.Height, false, Image.Format.Rgba8, rgbaData);
                    string outputPath = ProjectSettings.GlobalizePath("user://test_899.png");
                    Error saveErr = godotImage.SavePng(outputPath);
                    
                    if (saveErr == Error.Ok)
                    {
                        GD.Print($"Imagem salva em: {outputPath}");
                    }
                    else
                    {
                        GD.PrintErr($"Erro ao salvar: {saveErr}");
                    }
                }
                else
                {
                    GD.PrintErr("Sprite é null após LoadImageData");
                }
            }
            catch (Exception loadEx)
            {
                GD.PrintErr($"Erro ao carregar dados da imagem: {loadEx.Message}");
                GD.PrintErr(loadEx.StackTrace);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"Erro crítico: {e.Message}");
            GD.PrintErr(e.StackTrace);
        }
    }
}
