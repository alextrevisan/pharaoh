using System;
using System.IO;
using Pharaoh.VFS.Core.Formats.Util;

namespace Pharaoh.VFS.Core.Formats
{
    public class SGImage
    {
        private const int IsometricTileWidth = 58;
        private const int IsometricTileHeight = 30;
        private const int IsometricTileBytes = 1800;
        private const int IsometricLargeTileWidth = 78;
        private const int IsometricLargeTileHeight = 40;
        private const int IsometricLargeTileBytes = 3200;

        public int Offset;
        public int Length;
        public int UncompressedLength;
        public int InvertOffset;
        public int Width;
        public int Height;
        public int Type;
        public byte[] Flags;
        public int BitmapId;
        public int AlphaOffset;
        public int AlphaLength;

        public int OrigX;
        public int OrigY;
        public int OffX;
        public int OffY;

        public SGFile Sg;
        public SGImage InvertOf;
        public SGBitmap Bitmap;
        public SGSprite Sprite;
        public int Index;

        public bool DontLoad;

        public int UnknownQ;
        public int UnknownW;
        public short[] Unknown1;
        public byte[] Unknown2;

        public SGImage(int index, DataBuffer buffer, bool includeAlpha)
        {
            Index = index;

            Offset = buffer.ReadInt();
            Length = buffer.ReadInt();
            UncompressedLength = buffer.ReadInt();

            UnknownQ = buffer.ReadUShort();
            UnknownW = buffer.ReadUShort();

            InvertOffset = buffer.ReadInt();
            Width = buffer.ReadShort();
            Height = buffer.ReadShort();

            OrigX = buffer.ReadShort();
            OrigY = buffer.ReadShort();

            Unknown1 = buffer.ReadShorts(11);

            OffX = Unknown1[3] & 0xFFFF;
            OffY = Unknown1[4] & 0xFFFF;

            Type = buffer.ReadUShort();
            Flags = buffer.ReadBytes(4);
            BitmapId = buffer.ReadUByte();

            Unknown2 = buffer.ReadBytes(7);

            if (includeAlpha)
            {
                AlphaOffset = buffer.ReadInt();
                AlphaLength = buffer.ReadInt();
            }
        }

        public bool IsExtern()
        {
            return Flags[0] != 0;
        }

        public void LoadImageData(DataBuffer file555)
        {
            LoadImageData(file555, null);
        }

        public void LoadImageData(DataBuffer file555, DataBuffer externalBuffer)
        {
            if (Width <= 0 || Height <= 0 || Length <= 0)
            {
                //GD.PrintErr($"SGImage.LoadImageData: Index={Index}, Width={Width}, Height={Height}, Length={Length}, Offset={Offset}, Flags[0]={Flags[0]}, Type={Type}, BitmapId={BitmapId}");
                throw new Exception($"Invalid image data: {Width}x{Height} len: {Length}");
            }

            // Usar buffer externo se disponível e se a imagem for externa
            DataBuffer bufferToUse = (externalBuffer != null && IsExtern()) ? externalBuffer : file555;
            DataBuffer bufferZ = ExtractBuffer(bufferToUse);

            var data = new SGSprite(Width, Height)
            {
                OriginX = OrigX,
                OriginY = OrigY,
                OffsetX = OffX,
                OffsetY = OffY
            };

            DataBuffer buffer1 = bufferZ.Extract(0, Length);

            switch (Type)
            {
                case 0:
                case 1:
                case 10:
                case 12:
                case 13:
                    LoadPlainImage(data, buffer1);
                    break;

                case 30:
                    LoadIsometricImage(data, buffer1);
                    break;

                case 256:
                case 257:
                case 276:
                    LoadSpriteImage(data, buffer1);
                    break;

                default:
                    throw new Exception("Unknown image type: " + Type);
            }

            if (AlphaLength != 0)
            {
                var alphaBuffer = bufferZ.Extract(Length, -1);
                LoadAlphaMask(data, alphaBuffer);
            }
            Sprite = data;
        }

        private DataBuffer ExtractBuffer(DataBuffer file)
        {
            int dataLength = Length + AlphaLength;

            if (dataLength <= 0)
            {
                throw new Exception($"Data length invalid: {Width}x{Height}, Length={Length}, AlphaLength={AlphaLength}");
            }

            // Flags[0] contém um ajuste de offset apenas para imagens "externas" dentro do mesmo arquivo
            // Se Flags[0] == 0, usa o offset diretamente
            int offsetAdjustment = Flags[0] & 0xFF;
            int offset = Offset - offsetAdjustment;
            
            // Debug para imagens problemáticas
            if (offset < 0 || offset > file.Size())
            {
                //GD.PrintErr($"Offset inválido! Offset={Offset}, Flags[0]={Flags[0]}, adjustment={offsetAdjustment}, calculated={offset}, file size={file.Size()}");
                // Tentar usar offset direto sem ajuste
                offset = Offset;
            }

            return file.Extract(offset, dataLength);
        }

        private void LoadPlainImage(SGSprite data, DataBuffer buffer)
        {
            if (Height * Width * 2 != Length)
            {
                throw new Exception($"Image data length doesn't match image size {Width}x{Height} != {Length}");
            }

            int i = 0;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++, i += 2)
                {
                    data.Set555Pixel(x, y, buffer.GetByte(i) | (buffer.GetByte(i + 1) << 8));
                }
            }
        }

        private void LoadIsometricImage(SGSprite pixels, DataBuffer buffer)
        {
            WriteIsometricBase(pixels, buffer);
            WriteTransparentImage(pixels, buffer.Extract(UncompressedLength, Length - UncompressedLength));
        }

        private void LoadSpriteImage(SGSprite pixels, DataBuffer buffer)
        {
            WriteTransparentImage(pixels, buffer);
        }

        private void LoadAlphaMask(SGSprite pixels, DataBuffer buffer)
        {
            int i = 0;
            int x = 0, y = 0;
            int width = Width;
            int length = AlphaLength;

            while (i < length)
            {
                int c = buffer.Get(i++);
                if (c == 255)
                {
                    /* The next byte is the number of pixels to skip */
                    x += buffer.Get(i++);
                    while (x >= width)
                    {
                        y++;
                        x -= width;
                    }
                }
                else
                {
                    /* `c' is the number of image data bytes */
                    for (int j = 0; j < c; j++, i++)
                    {
                        pixels.SetAlphaPixel(x, y, buffer.Get(i));
                        x++;
                        if (x >= width)
                        {
                            y++;
                            x = 0;
                        }
                    }
                }
            }
        }

        private void WriteIsometricBase(SGSprite pixels, DataBuffer buffer)
        {
            int i, x, y;
            int width, height, heightOffset;
            int size = Flags[3] & 0xFF;
            int xOffset, yOffset;
            int tileBytes, tileHeight, tileWidth;

            width = Width;
            height = (width + 2) / 2; /* 58 -> 30, 118 -> 60, etc */
            heightOffset = Height - height;
            yOffset = heightOffset;

            if (size == 0)
            {
                if (height % IsometricTileHeight == 0)
                {
                    size = height / IsometricTileHeight;
                }
                else if (height % IsometricLargeTileHeight == 0)
                {
                    size = height / IsometricLargeTileHeight;
                }
            }

            /* Determine whether we should use the regular or large (emperor) tiles */
            if (IsometricTileHeight * size == height)
            {
                tileBytes = IsometricTileBytes;
                tileHeight = IsometricTileHeight;
                tileWidth = IsometricTileWidth;
            }
            else if (IsometricLargeTileHeight * size == height)
            {
                tileBytes = IsometricLargeTileBytes;
                tileHeight = IsometricLargeTileHeight;
                tileWidth = IsometricLargeTileWidth;
            }
            else
            {
                throw new Exception("Unknown tile size " + Width + "x" + Height);
            }

            /* Check if buffer length is enough: (width + 2) * height / 2 * 2bpp */
            if ((width + 2) * height != UncompressedLength)
            {
                throw new Exception("Data length doesn't match footprint size");
            }

            i = 0;
            for (y = 0; y < (size + (size - 1)); y++)
            {
                xOffset = (y < size ? (size - y - 1) : (y - size + 1)) * tileHeight;
                for (x = 0; x < (y < size ? y + 1 : 2 * size - y - 1); x++, i++)
                {
                    WriteIsometricTile(pixels, buffer.Extract(i * tileBytes, -1),
                        xOffset, yOffset, tileWidth, tileHeight);
                    xOffset += tileWidth + 2;
                }
                yOffset += tileHeight / 2;
            }
        }

        private void WriteIsometricTile(SGSprite pixels, DataBuffer buffer,
                                        int offsetX, int offsetY, int tileWidth, int tileHeight)
        {
            int halfHeight = tileHeight / 2;
            int x, y, i = 0;

            for (y = 0; y < halfHeight; y++)
            {
                int start = tileHeight - 2 * (y + 1);
                int end = tileWidth - start;
                for (x = start; x < end; x++, i += 2)
                {
                    pixels.Set555Pixel(offsetX + x, offsetY + y,
                        (buffer.Get(i + 1) << 8) | buffer.Get(i));
                }
            }
            for (y = halfHeight; y < tileHeight; y++)
            {
                int start = 2 * y - tileHeight;
                int end = tileWidth - start;
                for (x = start; x < end; x++, i += 2)
                {
                    pixels.Set555Pixel(offsetX + x, offsetY + y,
                        (buffer.Get(i + 1) << 8) | buffer.Get(i));
                }
            }
        }

        private void WriteTransparentImage(SGSprite pixels, DataBuffer buffer)
        {
            int i = 0;
            int x = 0, y = 0;
            int width = Width;

            while (i < buffer.Size())
            {
                int c = buffer.Get(i++);
                if (c == 255)
                {
                    /* The next byte is the number of pixels to skip */
                    x += buffer.Get(i++);
                    while (x >= width)
                    {
                        y++;
                        x -= width;
                    }
                }
                else
                {
                    /* `c' is the number of image data bytes */
                    for (int j = 0; j < c; j++, i += 2)
                    {
                        pixels.Set555Pixel(x, y, buffer.Get(i) | (buffer.Get(i + 1) << 8));
                        x++;
                        if (x >= width)
                        {
                            y++;
                            x = 0;
                        }
                    }
                }
            }
        }

        public string Find555Filename()
        {
            bool isExtern = IsExtern();
            string basename = isExtern ? Bitmap.Filename : Sg.Filename;

            int dot = basename.LastIndexOf('.');
            if (dot >= 0)
            {
                basename = basename.Substring(0, dot);
            }

            return basename + ".555";
        }

        public bool IsInverted()
        {
            return InvertOf != null;
        }
    }
}
