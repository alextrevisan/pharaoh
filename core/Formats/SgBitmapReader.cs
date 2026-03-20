using System;
using System.IO;

namespace Pharaoh.Core.Formats
{
    public class SgBitmapReader
    {
        private string _pixelFilePath;

        public SgBitmapReader(string pixelFilePath)
        {
            _pixelFilePath = pixelFilePath;
        }

        public byte[] GetPixelsRGBA(SgRecord record)
        {
            if (!File.Exists(_pixelFilePath)) return null;

            byte[] rgbaPixels = new byte[record.Width * record.Height * 4];

            using (var stream = File.OpenRead(_pixelFilePath))
            using (var reader = new BinaryReader(stream))
            {
                stream.Seek(record.Offset, SeekOrigin.Begin);

                if (record.Type == 0 || record.Type == 1)
                {
                    // Plain 555
                    for (int i = 0; i < record.Width * record.Height; i++)
                    {
                        ushort color555 = reader.ReadUInt16();
                        WritePixel(rgbaPixels, i, color555);
                    }
                }
                else if (record.Type >= 10 && record.Type <= 13)
                {
                    // RLE Compressed (Isometric/Transparent)
                    DecompressRLE(reader, rgbaPixels, record);
                }
            }

            return rgbaPixels;
        }

        private void DecompressRLE(BinaryReader reader, byte[] buffer, SgRecord record)
        {
            int totalPixels = (int)(record.Width * record.Height);
            int currentPixel = 0;

            while (currentPixel < totalPixels)
            {
                byte control = reader.ReadByte();
                
                if (control > 127)
                {
                    // Próximos (control - 128) pixels são transparentes
                    int count = control - 128;
                    for (int i = 0; i < count && currentPixel < totalPixels; i++)
                    {
                        int baseIdx = currentPixel * 4;
                        buffer[baseIdx + 0] = 0;
                        buffer[baseIdx + 1] = 0;
                        buffer[baseIdx + 2] = 0;
                        buffer[baseIdx + 3] = 0; // Transparente
                        currentPixel++;
                    }
                }
                else
                {
                    // Próximos (control) pixels são dados de cor brutos
                    for (int i = 0; i < control && currentPixel < totalPixels; i++)
                    {
                        ushort color555 = reader.ReadUInt16();
                        WritePixel(buffer, currentPixel, color555);
                        currentPixel++;
                    }
                }
            }
        }

        private void WritePixel(byte[] buffer, int pixelIndex, ushort color555)
        {
            int r = (color555 & 0x7C00) >> 10;
            int g = (color555 & 0x03E0) >> 5;
            int b = (color555 & 0x001F);

            int baseIdx = pixelIndex * 4;
            buffer[baseIdx + 0] = (byte)((r << 3) | (r >> 2));
            buffer[baseIdx + 1] = (byte)((g << 3) | (g >> 2));
            buffer[baseIdx + 2] = (byte)((b << 3) | (b >> 2));
            buffer[baseIdx + 3] = 255; 
        }
    }
}
