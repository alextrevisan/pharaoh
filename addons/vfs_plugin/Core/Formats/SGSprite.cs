using System;

namespace Pharaoh.VFS.Core.Formats
{
    public class SGSprite
    {
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int OriginX { get; set; }
        public int OriginY { get; set; }
        public int OffsetX { get; set; }
        public int OffsetY { get; set; }
        public int[] Pixels { get; private set; }

        public SGSprite(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[width * height];
        }

        private void SetRGB(int x, int y, int color)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            Pixels[x + y * Width] = color;
        }

        private int GetRGB(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return 0;
            return Pixels[x + y * Width];
        }

        public void Set555Pixel(int x, int y, int color)
        {
            // Transparent color mask (0xF81F)
            if (color == 0xF81F)
            {
                return;
            }

            // Shadow mask (0x7C00) - 40% opaque black
            if (color == 0x7C00)
            {
                SetRGB(x, y, (int)0x66000000);
                return;
            }

            int rgb = unchecked((int)0xFF000000);
            
            // Red: bits 10-14
            int r = (color & 0x7C00) >> 10;
            int g = (color & 0x03E0) >> 5;
            int b = (color & 0x001F);

            // Scale 5-bit to 8-bit
            int r8 = (r << 3) | (r >> 2);
            int g8 = (g << 3) | (g >> 2);
            int b8 = (b << 3) | (b >> 2);

            rgb |= (r8 << 16) | (g8 << 8) | b8;

            SetRGB(x, y, rgb);
        }

        public void SetAlphaPixel(int x, int y, int color)
        {
            // Only the first five bits of the alpha channel are used
            int alpha = ((color & 0x1F) << 3) | ((color & 0x1C) >> 2);

            int rgb = GetRGB(x, y);
            rgb = (rgb & 0x00FFFFFF) | (alpha << 24);
            SetRGB(x, y, rgb);
        }

        public byte[] GetRGBAData()
        {
            byte[] rgba = new byte[Width * Height * 4];
            for (int i = 0; i < Pixels.Length; i++)
            {
                int argb = Pixels[i];
                rgba[i * 4 + 0] = (byte)((argb >> 16) & 0xFF); // R
                rgba[i * 4 + 1] = (byte)((argb >> 8) & 0xFF);  // G
                rgba[i * 4 + 2] = (byte)(argb & 0xFF);         // B
                rgba[i * 4 + 3] = (byte)((argb >> 24) & 0xFF); // A
            }
            return rgba;
        }
    }
}
