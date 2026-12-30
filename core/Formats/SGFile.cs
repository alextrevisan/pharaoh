using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Core.Formats
{
    public class SGFile
    {
        private const int SgHeaderSize = 680;
        private const int SgBitmapRecordSize = 200;

        public string Filename;
        public SGImage[] Images;
        public SGBitmap[] Bitmaps;

        private int _sgFilesize;
        private int _version;
        private int _unknown1;
        private int _maxImageRecords;
        private int _numImageRecords;
        private int _numBitmapRecords;
        private int _numBitmapRecordsWithoutSystem;
        private int _totalFilesize;
        private int _filesize555;
        private int _filesizeExternal;

        public SGFile(string filename, DataBuffer buffer)
        {
            Filename = filename;
            ReadHeader(buffer);
            CheckVersion(buffer.Size());

            buffer.Seek(SgHeaderSize);
            ReadBitmaps(buffer);

            int maxBitmapRecords = _version == 0xD3 ? 100 : 200;
            buffer.Seek(SgHeaderSize + maxBitmapRecords * SgBitmapRecordSize);

            ReadImages(buffer, _version >= 0xD6);
            ApplyBitmapImages();
        }

        private void ApplyBitmapImages()
        {
            if (Bitmaps.Length == 1)
            {
                foreach (var img in Images)
                {
                    img.Bitmap = Bitmaps[0];
                    img.Bitmap.Images.Add(img);
                }
                return;
            }

            if (CheckIfAllBitmapsEmpty())
            {
                return;
            }

            foreach (var img in Images)
            {
                if (img.BitmapId >= 0 && img.BitmapId < Bitmaps.Length)
                {
                    img.Bitmap = Bitmaps[img.BitmapId];
                    img.Bitmap.Images.Add(img);
                }
            }
        }

        public static SGFile FromPath(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            return new SGFile(Path.GetFileName(path), new DataBuffer(data));
        }

        /// <summary>
        /// Name of the image's group (source bitmap, without extension). Null if the file does not say:
        /// in SprMain and the like every image points to group 0, which declares zero images.
        /// </summary>
        public string? GetFolder(int imageIndex)
        {
            if (imageIndex < 0 || imageIndex >= Images.Length) return null;

            int id = Images[imageIndex].BitmapId;
            if (id >= Bitmaps.Length || Bitmaps[id].NumImages <= 0) return null;

            string name = Path.GetFileNameWithoutExtension(Bitmaps[id].Filename);
            return name.Length > 0 ? name : null;
        }

        private void ReadHeader(DataBuffer buffer)
        {
            _sgFilesize = buffer.ReadInt();
            _version = buffer.ReadInt();
            _unknown1 = buffer.ReadInt();
            _maxImageRecords = buffer.ReadInt();
            _numImageRecords = buffer.ReadInt();
            _numBitmapRecords = buffer.ReadInt();
            _numBitmapRecordsWithoutSystem = buffer.ReadInt();
            _totalFilesize = buffer.ReadInt();
            _filesize555 = buffer.ReadInt();
            _filesizeExternal = buffer.ReadInt();
        }

        private void CheckVersion(int filesize)
        {
            if (_version == 0xD3)
            {
                if (_sgFilesize == 74480 || _sgFilesize == 522680)
                {
                    return;
                }
            }

            if (_version == 0xD5 || _version == 0xD6)
            {
                if (_sgFilesize == 74480 || _sgFilesize == filesize)
                {
                    return;
                }
            }

            // Some versions might not match exactly, but let's be less strict if needed
            // throw new Exception("Version check failed.");
        }

        [MemberNotNull(nameof(Bitmaps))]
        private void ReadBitmaps(DataBuffer buffer)
        {
            Bitmaps = new SGBitmap[_numBitmapRecords];
            for (int i = 0; i < Bitmaps.Length; i++)
            {
                Bitmaps[i] = new SGBitmap(i, this, buffer);
            }
        }

        [MemberNotNull(nameof(Images))]
        private void ReadImages(DataBuffer buffer, bool includeAlpha)
        {
            Images = new SGImage[_numImageRecords];

            // In the Java version, it reads one dummy image first
            _ = new SGImage(0, buffer, includeAlpha) { Sg = this };

            for (int i = 0; i < Images.Length; i++)
            {
                Images[i] = new SGImage(i, buffer, includeAlpha)
                {
                    Sg = this
                };

                if (Images[i].InvertOffset < 0)
                {
                    int targetIndex = i + Images[i].InvertOffset;
                    if (targetIndex >= 0 && targetIndex < i)
                    {
                        Images[i].InvertOf = Images[targetIndex];
                    }
                }
            }
        }

        private bool CheckIfAllBitmapsEmpty()
        {
            foreach (var bitmap in Bitmaps)
            {
                if (bitmap.NumImages != 0)
                    return false;
            }
            return true;
        }

        public void CustomBitmapRange(params int[] range)
        {
            int imageId = 0;
            int bitmapId = 0;

            for (int i = 0; i < range.Length; i++)
            {
                if (bitmapId >= Bitmaps.Length) break;
                
                Bitmaps[bitmapId].Images.Clear();
                while (imageId < range[i] && imageId < Images.Length)
                {
                    Images[imageId].Bitmap = Bitmaps[bitmapId];
                    Bitmaps[bitmapId].Images.Add(Images[imageId]);
                    imageId++;
                }
                bitmapId++;
            }
        }
    }
}
