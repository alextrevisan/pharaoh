using Godot;
using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using Pharaoh.Core.Vfs;
using pharaoh.Scripts.Core;

namespace Pharaoh.Scripts.Core
{
	/// <summary>
	/// Utility class for loading images from SG3/555 files.
	/// Handles external bitmap references automatically.
	/// </summary>
	public static class SGImageLoader
	{
		/// <summary>
		/// Cache of loaded 555 buffers, to avoid reading them again
		/// </summary>
		private static readonly System.Collections.Generic.Dictionary<string, DataBuffer> _bufferCache = new();

		/// <summary>
		/// Cache of loaded SG3 files
		/// </summary>
		private static readonly System.Collections.Generic.Dictionary<string, SGFile> _sgFileCache = new();

		/// <summary>
		/// Load an image from SG3/555 files and return as ImageTexture.
		/// Automatically handles external bitmap references.
		/// </summary>
		/// <param name="sgPath">Path inside the game folder (e.g., "Data/Expansion.sg3")</param>
		/// <param name="imageIndex">Index of the image to load</param>
		/// <returns>ImageTexture or null if failed</returns>
		public static ImageTexture LoadImage(string sgPath, int imageIndex) => ToTexture(LoadPixels(sgPath, imageIndex));

		/// <summary>
		/// Like LoadImage, but returns the pixels, for composing other images. An isometric image may come without its
		/// ground, with only what stands over it.
		/// </summary>
		public static Image LoadPixels(string sgPath, int imageIndex, bool topOnly = false)
		{
			// The editor loads resources on several threads, and the caches are shared.
			lock (_sgFileCache)
				return LoadPixelsLocked(sgPath, imageIndex, topOnly);
		}

		/// <summary>A figure and the point of it that touches the ground, or null if it cannot be read.</summary>
		public static (ImageTexture Texture, Vector2I Foot)? LoadSprite(string sgPath, int imageIndex)
		{
			lock (_sgFileCache)
			{
				if (ToTexture(LoadPixelsLocked(sgPath, imageIndex)) is not { } texture) return null;
				var image = _sgFileCache[sgPath].Images[imageIndex];
				return (texture, new Vector2I(image.OffX, image.OffY));
			}
		}

		/// <summary>What moves over an image, from its upper left corner, or null if nothing does.</summary>
		public static (Texture2D[] Frames, Vector2I At, int Pace, Vector2I Size)? LoadAnimation(string sgPath, int imageIndex)
		{
			lock (_sgFileCache)
			{
				if (LoadPixelsLocked(sgPath, imageIndex) == null) return null;
				var images = _sgFileCache[sgPath].Images;
				var image  = images[imageIndex];
				// In some, the following images are other versions of the building and not frames. Those have no place for them.
				if (image.AnimationFrames == 0 || (image.AnimationX, image.AnimationY) == (0, 0) || images[imageIndex + 1].IsIsometric) return null;
				var frames = Enumerable.Range(imageIndex + 1, image.AnimationFrames)
					.Select(index => ToTexture(LoadPixelsLocked(sgPath, index))).OfType<Texture2D>().ToArray();
				return frames.Length == 0 ? null : (ThereAndBack(image, frames), new Vector2I(image.AnimationX, image.AnimationY), image.AnimationPace, new Vector2I(image.Width, image.Height));
			}
		}

		// The original stays twice as long in the first and the last ones when it turns back.
		private static Texture2D[] ThereAndBack(SGImage image, Texture2D[] frames) => image.AnimationReturns ? [..frames, ..frames.Reverse()] : frames;

		/// <summary>The same for the images whose frames are in another archive, where the image says only how many and how slow. Each frame has
		/// its own size and point of support, which all go to the same place, so here they come with the size of the largest. Those of people who look to
		/// several sides are a <paramref name="step"/> apart. After the <paramref name="most"/> that there are, the last one stays.</summary>
		public static (Texture2D[] Frames, Vector2I At, int Pace)? LoadAnimation(string sgPath, int imageIndex, string framesPath, int first, Vector2I place, int step = 1, int most = int.MaxValue)
		{
			lock (_sgFileCache)
			{
				if (LoadPixelsLocked(sgPath, imageIndex) == null) return null;
				var image  = _sgFileCache[sgPath].Images[imageIndex];
				var frames = Enumerable.Range(0, image.AnimationFrames).Select(frame => first + Math.Min(frame, most - 1) * step).Select(index => (Index: index, Pixels: LoadPixelsLocked(framesPath, index)))
					.Where(frame => frame.Pixels != null)
					.Select(frame => (frame.Pixels, Area: new Rect2I(-FootOf(_sgFileCache[framesPath].Images[frame.Index]), frame.Pixels.GetSize()))).ToArray();
				if (frames.Length == 0) return null;
				var whole = frames.Select(frame => frame.Area).Aggregate((one, other) => one.Merge(other));
				return (ThereAndBack(image, frames.Select(frame => (Texture2D)ToTexture(Within(frame.Pixels, frame.Area, whole))).ToArray()),
					place + whole.Position, image.AnimationPace);
			}
		}

		private static Vector2I FootOf(SGImage image) => new(image.OffX, image.OffY);

		private static Image Within(Image pixels, Rect2I area, Rect2I whole)
		{
			var image = Image.CreateEmpty(whole.Size.X, whole.Size.Y, false, pixels.GetFormat());
			image.BlitRect(pixels, new Rect2I(Vector2I.Zero, area.Size), area.Position - whole.Position);
			return image;
		}

		/// <summary>
		/// Loads an image by its address vfs://File.sg3/group/index.png.
		/// </summary>
		/// <returns>ImageTexture, or null if the address or the image does not exist</returns>
		public static ImageTexture LoadVfs(string address)
		{
			var path = VfsPath.Parse(address);
			if (path == null)
			{
				GD.PrintErr($"SGImageLoader: invalid address: {address}");
				return null;
			}

			string sgPath = $"Data/{path.Archive}.sg3";
			if (GameFolder.Resolve(sgPath) == null)
			{
				GD.PushWarning($"SGImageLoader: {sgPath} not found in the game folder ({address})");
				return null;
			}

			lock (_sgFileCache)
			{
				var texture = ToTexture(LoadPixelsLocked(sgPath, path.Index));
				if (texture == null || path.Folder == null) return texture;

				// A wrong group suggests a wrong index: better to warn than to show another image.
				string folder = _sgFileCache[sgPath].GetFolder(path.Index);
				if (string.Equals(folder, path.Folder, StringComparison.OrdinalIgnoreCase)) return texture;

				GD.PrintErr($"SGImageLoader: image {path.Index} belongs to group '{folder}', not '{path.Folder}' ({address})");
				return null;
			}
		}

		/// <summary>Composes an image from neighboring pieces (see VfsAtlas). Null if any piece is missing.</summary>
		public static ImageTexture LoadAtlas(VfsAtlas atlas)
		{
			string sgPath = $"Data/{atlas.Archive}.sg3";
			if (GameFolder.Resolve(sgPath) == null)
			{
				GD.PushWarning($"SGImageLoader: {sgPath} not found in the game folder");
				return null;
			}

			var tiles = Array.ConvertAll(atlas.Rows, row => Array.ConvertAll(row, i => i == 0 ? null : LoadPixels(sgPath, i)));
			for (int r = 0; r < tiles.Length; r++)
				for (int c = 0; c < tiles[r].Length; c++)
					if (tiles[r][c] == null && atlas.Rows[r][c] != 0) return null;

			// Each column and row takes the size of its largest piece.
			int columns = tiles[0].Length;
			var widths  = Enumerable.Range(0, columns).Select(c => tiles.Max(row => row[c]?.GetWidth() ?? 0)).ToArray();
			var heights = tiles.Select(row => row.Max(t => t?.GetHeight() ?? 0)).ToArray();

			var image = Image.CreateEmpty(widths.Sum(), heights.Sum(), false, Image.Format.Rgba8);
			if (atlas.Ground != 0)
			{
				if (LoadPixels(sgPath, atlas.Ground) is not { } ground) return null;
				for (int y = 0; y < image.GetHeight(); y += ground.GetHeight())
					for (int x = 0; x < image.GetWidth(); x += ground.GetWidth())
						image.BlitRect(ground, new Rect2I(Vector2I.Zero, ground.GetSize()), new Vector2I(x, y));
			}
			for (int r = 0, y = 0; r < tiles.Length; y += heights[r++])
				for (int c = 0, x = 0; c < columns; x += widths[c++])
					if (tiles[r][c] is { } tile)
						image.BlendRect(tile, new Rect2I(Vector2I.Zero, tile.GetSize()), new Vector2I(x, y));
			return ImageTexture.CreateFromImage(image);
		}

		private static ImageTexture ToTexture(Image image) => image == null ? null : ImageTexture.CreateFromImage(image);

		private static Image LoadPixelsLocked(string sgPath, int imageIndex, bool topOnly = false)
		{
			try
			{
				// Load the SGFile
				if (!_sgFileCache.TryGetValue(sgPath, out var sg))
				{
					string globalSgPath = GameFolder.Resolve(sgPath);
					if (globalSgPath == null)
					{
						GD.PrintErr($"SGImageLoader: SG3 not found: {sgPath}");
						return null;
					}
					sg = SGFile.FromPath(globalSgPath);
					_sgFileCache[sgPath] = sg;
				}

				if (imageIndex < 0 || imageIndex >= sg.Images.Length)
				{
					GD.PrintErr($"SGImageLoader: Index {imageIndex} out of range (0-{sg.Images.Length - 1})");
					return null;
				}

				var img = sg.Images[imageIndex];
				if (img == null || img.Width <= 0 || img.Height <= 0)
				{
					GD.PrintErr($"SGImageLoader: Invalid image {imageIndex}");
					return null;
				}

				// Without pixels of its own, it is another image of the file mirrored.
				if (img.Length == 0 && img.InvertOffset != 0)
				{
					int source = imageIndex + img.InvertOffset;
					if (source < 0 || source >= sg.Images.Length || sg.Images[source].Length == 0) return null;
					var mirrored = LoadPixelsLocked(sgPath, source, topOnly);
					mirrored?.FlipX();
					return mirrored;
				}

				// Determine which 555 buffer to use
				DataBuffer mainBuffer = GetOrLoadBuffer(sgPath);
				DataBuffer externalBuffer = null;

				// Check whether an external buffer is needed
				if (img.IsExtern() && img.BitmapId >= 0 && img.BitmapId < sg.Bitmaps.Length)
				{
					var bitmap = sg.Bitmaps[img.BitmapId];
					if (!string.IsNullOrEmpty(bitmap.Filename))
					{
						externalBuffer = LoadExternalBuffer(sgPath, bitmap.Filename);
					}
				}

				// Load the image data
				img.LoadImageData(mainBuffer, externalBuffer, topOnly);

				if (img.Sprite == null)
				{
					GD.PrintErr($"SGImageLoader: Sprite is null for image {imageIndex}");
					return null;
				}

				// Convert to ImageTexture
				byte[] rgbaData = img.Sprite.GetRGBAData();
				var godotImage = Image.CreateFromData(img.Sprite.Width, img.Sprite.Height, false, Image.Format.Rgba8, rgbaData);
				return godotImage;
			}
			catch (Exception e)
			{
				GD.PrintErr($"SGImageLoader: Error loading image {imageIndex} from {sgPath}: {e.Message}");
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
				string globalSgPath = GameFolder.Resolve(sgPath);
				if (globalSgPath == null)
				{
					GD.PrintErr($"SGImageLoader: SG3 not found: {sgPath}");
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
					catch (Exception)
					{
						//GD.PrintErr($"SGImageLoader: Failed to load image {i}: {e.Message}");
					}
				}
			}
			catch (Exception e)
			{
				GD.PrintErr($"SGImageLoader: Critical error loading all images: {e.Message}");
			}

			return result;
		}

		#region Private Methods

		private static DataBuffer GetOrLoadBuffer(string sgPath)
		{
			string pixelPath = sgPath.Replace(".sg3", ".555").Replace(".sg2", ".555");
			
			if (!_bufferCache.TryGetValue(pixelPath, out var buffer))
			{
				string globalPixelPath = GameFolder.Resolve(pixelPath);
				if (globalPixelPath == null)
				{
					GD.PrintErr($"SGImageLoader: 555 not found: {pixelPath}");
					return null;
				}
				buffer = new DataBuffer(File.ReadAllBytes(globalPixelPath));
				_bufferCache[pixelPath] = buffer;
			}
			return buffer;
		}

		private static DataBuffer LoadExternalBuffer(string sgPath, string bitmapFilename)
		{
			string baseDir = Path.GetDirectoryName(GameFolder.Resolve(sgPath));
			return LoadExternalBufferFromDir(baseDir, bitmapFilename);
		}

		private static DataBuffer LoadExternalBufferFromDir(string baseDir, string bitmapFilename)
		{
			// Convert the .bmp/.sg3 extension to .555
			string externFilename = bitmapFilename;
			if (externFilename.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
			{
				externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
			}
			else if (externFilename.EndsWith(".sg3", StringComparison.OrdinalIgnoreCase))
			{
				externFilename = externFilename.Substring(0, externFilename.Length - 4) + ".555";
			}

			string extern555Path = GameFiles.FindIgnoreCase(baseDir, externFilename);

			if (extern555Path != null)
			{
				string cacheKey = extern555Path;
				if (!_bufferCache.TryGetValue(cacheKey, out var buffer))
				{
					buffer = new DataBuffer(File.ReadAllBytes(extern555Path));
					_bufferCache[cacheKey] = buffer;
				}
				return buffer;
			}

			GD.PrintErr($"SGImageLoader: External file not found: {externFilename}");
			return null;
		}

		#endregion
	}
}
