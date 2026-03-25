using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using Godot;

namespace Pharaoh.Scripts.Core
{
	public class MetadataExporter
	{
		public class ImageMetadata
		{
			public int Index { get; set; }
			public int Offset { get; set; }
			public int Length { get; set; }
			public int Width { get; set; }
			public int Height { get; set; }
			public int Type { get; set; }
			public string Flags { get; set; }
			public int AlphaOffset { get; set; }
			public int AlphaLength { get; set; }
			public int OffX { get; set; }
			public int OffY { get; set; }
			public int OrigX { get; set; }
			public int OrigY { get; set; }
			public string SgFile { get; set; }
			public string BitmapFile { get; set; }
		}

		public static void Export(string assetsIniPath, string outputPath)
		{
			if (!File.Exists(assetsIniPath))
			{
				GD.PrintErr($"Assets INI not found: {assetsIniPath}");
				return;
			}

			var lines = File.ReadAllLines(assetsIniPath);
			var metadata = new Dictionary<string, List<ImageMetadata>>();

			foreach (var line in lines)
			{
				if (string.IsNullOrWhiteSpace(line) || line.StartsWith("[") || !line.Contains("="))
					continue;

				var parts = line.Split('=');
				var key = parts[0].Trim();
				var relativeSgPath = parts[1].Trim().Trim('"');
				
				// Fix case sensitivity: assets.ini uses 'pharaoh/Data', filesystem has 'Pharaoh/Data'
				if (relativeSgPath.StartsWith("pharaoh/")) {
					relativeSgPath = "Pharaoh/" + relativeSgPath.Substring(8);
				}

				string fullSgPath = ProjectSettings.GlobalizePath("res://" + relativeSgPath);

				if (!File.Exists(fullSgPath))
				{
					GD.Print($"File not found: {fullSgPath}");
					continue;
				}

				GD.Print($"Processing {key}...");
				try {
					var sg = SGFile.FromPath(fullSgPath);
					var images = new List<ImageMetadata>();

					for (int i = 0; i < sg.Images.Length; i++)
					{
						var img = sg.Images[i];
						if (img == null) continue;
						
						images.Add(new ImageMetadata
						{
							Index = img.Index,
							Offset = img.Offset,
							Length = img.Length,
							Width = img.Width,
							Height = img.Height,
							Type = img.Type,
							Flags = BitConverter.ToString(img.Flags),
							AlphaOffset = img.AlphaOffset,
							AlphaLength = img.AlphaLength,
							OffX = img.OffX,
							OffY = img.OffY,
							OrigX = img.OrigX,
							OrigY = img.OrigY,
							SgFile = relativeSgPath,
							BitmapFile = img.Bitmap?.Filename ?? ""
						});
					}

					metadata[key] = images;
				} catch (Exception e) {
					GD.PrintErr($"Error processing {key}: {e.Message}");
				}
			}

			var json = JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true });
			File.WriteAllText(ProjectSettings.GlobalizePath("res://" + outputPath), json);
			GD.Print($"Metadata exported to {outputPath}");
		}
	}
}
