using System;
using System.IO;
using Pharaoh.Core.Formats;
using Pharaoh.Core.Formats.Util;
using System.Drawing; // Might need a library for this, but let's see if we can use a simpler approach

namespace Pharaoh.Scripts.Core
{
    public class TempExtractor
    {
        public void ExtractImage(string sgPath, string file555Path, int index, string outputPath)
        {
            var sg = SGFile.FromPath(sgPath);
            if (index < 0 || index >= sg.Images.Length) return;

            var img = sg.Images[index];
            var data555 = new DataBuffer(File.ReadAllBytes(file555Path));
            img.LoadImageData(data555);

            // Since we might not have System.Drawing easily, let's just save as a raw or simple format
            // Or use Godot's Image class if running inside Godot
        }
    }
}
