using Godot;
using System;
using System.IO;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Scripts.Core
{
    /// <summary>
    /// Utility class for loading images from SG3/555 files.
    /// Handles external bitmap references automatically.
    /// </summary>
    public static class SGImageLoader
    {
        /// <summary>
        /// Cache de buffers 555 carregados para evitar re-leitura
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, DataBuffer> _bufferCache = new();

        /// <summary>
        /// Cache de arquivos SG3 carregados
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, SGFile> _sgFileCache = new();

        /// <summary>
        /// Load an image from SG3/555 files and return as ImageTexture.
        /// Automatically handles external bitmap references.
        /// </summary>
        /// <param name="sgPath">Path to the .sg3 file (e.g., "res://Pharaoh/Data/Expansion.sg3")</param>
        /// <param name="imageIndex">Index of the image to load</param>
        /// <returns>ImageTexture or null if failed</returns>
        public static ImageTexture LoadImage(string sgPath, int imageIndex)
        {
            try
            {
                // Carregar SGFile
                if (!_sgFileCache.TryGetValue(sgPath, out var sg))
                {
                    string globalSgPath = ProjectSettings.GlobalizePath(sgPath);
                    if (!File.Exists(globalSgPath))
                    {
                        GD.PrintErr($"SGImageLoader: SG3 não encontrado: {globalSgPath}");
                        return null;
                    }
                    sg = SGFile.FromPath(globalSgPath);
                    _sgFileCache[sgPath] = sg;
                }

                if (imageIndex < 0 || imageIndex >= sg.Images.Length)
                {
                    GD.PrintErr($"SGImageLoader: Índice {imageIndex} fora do range (0-{sg.Images.Length - 1})");
                    return null;
                }

                var img = sg.Images[imageIndex];
                if (img == null || img.Width <= 0 || img.Height <= 0)
                {
                    GD.PrintErr($"SGImageLoader: Imagem {imageIndex} inválida");
                    return null;
                }

                // Determinar qual buffer 555 usar
                DataBuffer mainBuffer = GetOrLoadBuffer(sgPath);
                DataBuffer externalBuffer = null;

                // Verificar se precisa de buffer externo
                if (img.IsExtern() && img.BitmapId >= 0 && img.BitmapId < sg.Bitmaps.Length)
                {
                    var bitmap = sg.Bitmaps[img.BitmapId];
                    if (!string.IsNullOrEmpty(bitmap.Filename))
                    {
                        externalBuffer = LoadExternalBuffer(sgPath, bitmap.Filename);
                    }
                }

                // Carregar dados da imagem
                img.LoadImageData(mainBuffer, externalBuffer);

                if (img.Sprite == null)
                {
                    GD.PrintErr($"SGImageLoader: Sprite é null para imagem {imageIndex}");
                    return null;
                }

                // Converter para ImageTexture
                byte[] rgbaData = img.Sprite.GetRGBAData();
                var godotImage = Image.CreateFromData(img.Sprite.Width, img.Sprite.Height, false, Image.Format.Rgba8, rgbaData);
                return ImageTexture.CreateFromImage(godotImage);
            }
            catch (Exception e)
            {
                GD.PrintErr($"SGImageLoader: Erro ao carregar imagem {imageIndex} de {sgPath}: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Load an image with fallback to alternative SG3 files.
        /// </summary>
        /// <param name="primarySgPath">Primary SG3 file path</param>
        /// <param name="imageIndex">Index of the image</param>
        /// <param name="fallbackPaths">Alternative SG3 files to try if primary fails</param>
        /// <returns>ImageTexture or null if all attempts fail</returns>
        public static ImageTexture LoadImageWithFallback(string primarySgPath, int imageIndex, params string[] fallbackPaths)
        {
            var texture = LoadImage(primarySgPath, imageIndex);
            if (texture != null) return texture;

            foreach (var fallbackPath in fallbackPaths)
            {
                texture = LoadImage(fallbackPath, imageIndex);
                if (texture != null) return texture;
            }

            return null;
        }

        /// <summary>
        /// Clear all cached buffers and SGFiles.
        /// Call this when freeing memory or reloading assets.
        /// </summary>
        public static void ClearCache()
        {
            _bufferCache.Clear();
            _sgFileCache.Clear();
        }

        /// <summary>
        /// Clear specific SG3 from cache.
        /// </summary>
        public static void ClearCacheFor(string sgPath)
        {
            if (_sgFileCache.ContainsKey(sgPath))
                _sgFileCache.Remove(sgPath);
        }

        /// <summary>
        /// Load all images from an SG3 file as ImageTextures.
        /// Returns a dictionary with index -> texture mapping.
        /// </summary>
        /// <param name="sgPath">Path to the .sg3 file</param>
        /// <returns>Dictionary of index to ImageTexture, skipping invalid images</returns>
        public static System.Collections.Generic.Dictionary<int, ImageTexture> LoadAllImages(string sgPath)
        {
            var result = new System.Collections.Generic.Dictionary<int, ImageTexture>();
            
            try
            {
                string globalSgPath = ProjectSettings.GlobalizePath(sgPath);
                if (!File.Exists(globalSgPath))
                {
                    GD.PrintErr($"SGImageLoader: SG3 não encontrado: {globalSgPath}");
                    return result;
                }

                var sg = SGFile.FromPath(globalSgPath);
                var mainBuffer = GetOrLoadBuffer(sgPath);
                string baseDir = Path.GetDirectoryName(globalSgPath);

                for (int i = 0; i < sg.Images.Length; i++)
                {
                    var img = sg.Images[i];
                    if (img == null || img.Width <= 0 || img.Height <= 0) continue;

                    DataBuffer externalBuffer = null;
                    
                    if (img.IsExtern() && img.BitmapId >= 0 && img.BitmapId < sg.Bitmaps.Length)
                    {
                        var bitmap = sg.Bitmaps[img.BitmapId];
                        if (!string.IsNullOrEmpty(bitmap.Filename))
                        {
                            externalBuffer = LoadExternalBufferFromDir(baseDir, bitmap.Filename);
                        }
                    }

                    try
                    {
                        img.LoadImageData(mainBuffer, externalBuffer);
                        
                        if (img.Sprite == null) continue;

                        byte[] rgbaData = img.Sprite.GetRGBAData();
                        var godotImage = Image.CreateFromData(img.Sprite.Width, img.Sprite.Height, false, Image.Format.Rgba8, rgbaData);
                        var texture = ImageTexture.CreateFromImage(godotImage);
                        result[i] = texture;
                    }
                    catch (Exception e)
                    {
                        GD.PrintErr($"SGImageLoader: Falha ao carregar imagem {i}: {e.Message}");
                    }
                }
            }
            catch (Exception e)
            {
                GD.PrintErr($"SGImageLoader: Erro crítico ao carregar todas as imagens: {e.Message}");
            }

            return result;
        }

        #region Private Methods

        private static DataBuffer GetOrLoadBuffer(string sgPath)
        {
            string pixelPath = sgPath.Replace(".sg3", ".555").Replace(".sg2", ".555");
            
            if (!_bufferCache.TryGetValue(pixelPath, out var buffer))
            {
                string globalPixelPath = ProjectSettings.GlobalizePath(pixelPath);
                if (!File.Exists(globalPixelPath))
                {
                    GD.PrintErr($"SGImageLoader: 555 não encontrado: {globalPixelPath}");
                    return null;
                }
                buffer = new DataBuffer(File.ReadAllBytes(globalPixelPath));
                _bufferCache[pixelPath] = buffer;
            }
            return buffer;
        }

        private static DataBuffer LoadExternalBuffer(string sgPath, string bitmapFilename)
        {
            string baseDir = Path.GetDirectoryName(ProjectSettings.GlobalizePath(sgPath));
            return LoadExternalBufferFromDir(baseDir, bitmapFilename);
        }

        private static DataBuffer LoadExternalBufferFromDir(string baseDir, string bitmapFilename)
        {
            // Converter extensão .bmp/.sg3 para .555
            string externFilename = bitmapFilename;
            if (externFilename.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
            {
                externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
            }
            else if (externFilename.EndsWith(".sg3", StringComparison.OrdinalIgnoreCase))
            {
                externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
            }

            string extern555Path = Path.Combine(baseDir, externFilename);

            if (File.Exists(extern555Path))
            {
                string cacheKey = extern555Path;
                if (!_bufferCache.TryGetValue(cacheKey, out var buffer))
                {
                    buffer = new DataBuffer(File.ReadAllBytes(extern555Path));
                    _bufferCache[cacheKey] = buffer;
                }
                return buffer;
            }

            // Fallback: tentar em Pharaoh/Data
            string fallbackPath = Path.Combine(ProjectSettings.GlobalizePath("res://Pharaoh/Data"), externFilename);
            if (File.Exists(fallbackPath))
            {
                string cacheKey = fallbackPath;
                if (!_bufferCache.TryGetValue(cacheKey, out var buffer))
                {
                    buffer = new DataBuffer(File.ReadAllBytes(fallbackPath));
                    _bufferCache[cacheKey] = buffer;
                }
                GD.Print($"SGImageLoader: Usando fallback {externFilename}");
                return buffer;
            }

            GD.PrintErr($"SGImageLoader: Arquivo externo não encontrado: {externFilename}");
            return null;
        }

        #endregion
    }
}
