using System;
using System.Collections.Generic;
using Pharaoh.VFS.Core.Formats.Util;

namespace Pharaoh.VFS.Core.Formats
{
    public class SGBitmap
    {
        public string Filename; // 65
        public string Comment; // 51
        public int Width;
        public int Height;
        public int NumImages;
        public int StartIndex;
        public int EndIndex;

        public SGFile Sg;
        public int Index;
        public bool IsSystem;

        public List<SGImage> Images = new List<SGImage>();

        public byte[] Unknown;

        public SGBitmap(int index, SGFile sg, DataBuffer buffer)
        {
            Index = index;
            Sg = sg;

            Filename = buffer.ReadString(65);
            Comment = buffer.ReadString(51);

            Width = buffer.ReadInt();
            Height = buffer.ReadInt();
            NumImages = buffer.ReadInt();
            StartIndex = buffer.ReadInt();
            EndIndex = buffer.ReadInt();

            Unknown = buffer.ReadBytes(64);

            IsSystem = string.Equals(Filename, "system.bmp", StringComparison.OrdinalIgnoreCase) || 
                       string.Equals(Filename, "zeus_system.bmp", StringComparison.OrdinalIgnoreCase);
        }
    }
}
