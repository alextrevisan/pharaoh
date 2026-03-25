using Godot;
using System;
using System.IO;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

public partial class DebugExpansion899 : Node
{
    public override void _Ready()
    {
        GD.Print("=== Debug Expansion Imagem 899 ===");
        
        string sgPath = ProjectSettings.GlobalizePath("res://Pharaoh/Data/Expansion.sg3");
        string data555Path = ProjectSettings.GlobalizePath("res://Pharaoh/Data/Expansion.555");
        
        if (!File.Exists(sgPath))
        {
            GD.PrintErr($"SG3 não encontrado: {sgPath}");
            return;
        }
        
        try
        {
            var sg = SGFile.FromPath(sgPath);
            GD.Print($"SG carregado: {sg.Images.Length} imagens, {sg.Bitmaps.Length} bitmaps");
            
            // Verificar imagem 899
            CheckImage(sg, 899, data555Path);
            
            // Verificar imagens próximas para comparação
            for (int i = 895; i <= 905; i++)
            {
                if (i < sg.Images.Length)
                {
                    CheckImage(sg, i, data555Path, false);
                }
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"Erro crítico: {e.Message}");
        }
    }
    
    private void CheckImage(SGFile sg, int index, string data555Path, bool detailed = true)
    {
        var img = sg.Images[index];
        if (img == null)
        {
            if (detailed) GD.Print($"Imagem {index}: NULL");
            return;
        }
        
        string externStatus = img.IsExtern() ? $"EXTERN (Flags[0]={img.Flags[0]})" : "INTERNA";
        
        if (detailed)
        {
            GD.Print($"\n=== Imagem {index} ===");
            GD.Print($"  Dimensões: {img.Width}x{img.Height}");
            GD.Print($"  Type: {img.Type}");
            GD.Print($"  Offset: {img.Offset}, Length: {img.Length}");
            GD.Print($"  AlphaOffset: {img.AlphaOffset}, AlphaLength: {img.AlphaLength}");
            GD.Print($"  BitmapId: {img.BitmapId}");
            GD.Print($"  Status: {externStatus}");
            GD.Print($"  OffX: {img.OffX}, OffY: {img.OffY}");
            
            if (img.BitmapId < sg.Bitmaps.Length)
            {
                var bitmap = sg.Bitmaps[img.BitmapId];
                GD.Print($"  Bitmap[{img.BitmapId}]: {bitmap.Filename} (extern: {bitmap.Filename != ""})");
            }
        }
        else
        {
            GD.Print($"Imagem {index}: {img.Width}x{img.Height}, Type={img.Type}, {externStatus}");
        }
        
        // Tentar carregar dados
        try
        {
            var data555 = new DataBuffer(File.ReadAllBytes(data555Path));
            img.LoadImageData(data555);
            
            if (img.Sprite != null)
            {
                int opaquePixels = CountOpaquePixels(img.Sprite);
                if (detailed)
                {
                    GD.Print($"  Sprite carregada: {img.Sprite.Width}x{img.Sprite.Height}");
                    GD.Print($"  Pixels opacos: {opaquePixels} de {img.Sprite.Width * img.Sprite.Height}");
                }
                else
                {
                    GD.Print($"  -> OK ({opaquePixels} pixels opacos)");
                }
            }
            else
            {
                if (detailed) GD.PrintErr($"  ERRO: Sprite é null após LoadImageData");
                else GD.Print($"  -> ERRO: Sprite null");
            }
        }
        catch (Exception e)
        {
            if (detailed) GD.PrintErr($"  ERRO ao carregar: {e.Message}");
            else GD.Print($"  -> EXCEÇÃO: {e.Message}");
        }
    }
    
    private int CountOpaquePixels(SGSprite sprite)
    {
        byte[] rgba = sprite.GetRGBAData();
        int count = 0;
        for (int i = 3; i < rgba.Length; i += 4)
        {
            if (rgba[i] > 0) count++;
        }
        return count;
    }
}
