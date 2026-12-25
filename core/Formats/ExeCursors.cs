using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Pharaoh.Core.Formats
{
    /// <summary>A mouse pointer: four bytes for each pixel, red, green, blue and alpha, and the pixel that points.</summary>
    public sealed record ExeCursor(int Width, int Height, int HotX, int HotY, byte[] Pixels);

    /// <summary>The mouse pointers and the icon kept in the resources of a Windows program.</summary>
    public static class ExeCursors
    {
        private const int CursorType = 1, IconType = 3, GroupType = 12;
        private const uint IsFolder = 0x80000000;

        /// <summary>The pointers by their number in the program. Those that are not understood are left out.</summary>
        public static IReadOnlyDictionary<int, ExeCursor> Read(byte[] exe)
        {
            var found = new Dictionary<int, ExeCursor>();
            try
            {
                if (ResourcesOf(exe) is not { } section) return found;
                var images = new Dictionary<int, (int At, int Size)>();
                foreach (var (type, number, at, size) in section.Entries())
                    if (type == CursorType) images[number] = (at, size);
                foreach (var (type, number, at, _) in section.Entries())
                {
                    if (type != GroupType || U16(exe, at + 4) == 0) continue;
                    // Six bytes of header and then fourteen for each size, the last two with the number of the image.
                    if (images.TryGetValue(U16(exe, at + 6 + 12), out var image) && Decode(exe, image.At) is { } cursor) found[number] = cursor;
                }
            }
            catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException or OverflowException)
            {
                // Not a program, or a broken one: the pointers found so far will do.
            }
            return found;
        }

        private sealed record Section(byte[] Exe, int Start, uint Address)
        {
            public IEnumerable<(int Type, int Number, int At, int Size)> Entries()
            {
                foreach (var (type, names) in Folder(Start))
                foreach (var (number, languages) in Folder(Inside(names)))
                foreach (var (_, data) in Folder(Inside(languages)))
                {
                    int entry = Start + (int)data;
                    yield return (type, number, (int)(U32(Exe, entry) - Address) + Start, (int)U32(Exe, entry + 4));
                    break; // one language is enough
                }
            }

            private int Inside(uint offset) => Start + (int)(offset & ~IsFolder);

            /// <summary>What a folder has with a number. Things with names are not used by the game.</summary>
            private IEnumerable<(int Number, uint Offset)> Folder(int at)
            {
                int named = U16(Exe, at + 12), numbered = U16(Exe, at + 14);
                for (int i = named; i < named + numbered; i++) yield return ((int)U32(Exe, at + 16 + i * 8), U32(Exe, at + 16 + i * 8 + 4));
            }
        }

        private static Section? ResourcesOf(byte[] exe)
        {
            if (exe.Length < 64 || exe[0] != 'M' || exe[1] != 'Z') return null;
            int header = (int)U32(exe, 60);
            if (U32(exe, header) != 0x4550) return null; // PE
            int sections = U16(exe, header + 6), first = header + 24 + U16(exe, header + 20);
            for (int i = 0; i < sections; i++)
            {
                int at = first + i * 40;
                if (Encoding.ASCII.GetString(exe, at, 8).TrimEnd('\0') == ".rsrc") return new Section(exe, (int)U32(exe, at + 20), U32(exe, at + 12));
            }
            return null;
        }

        /// <summary>The largest icon of the program that is understood, or null. It has no hot spot.</summary>
        public static ExeCursor? ReadIcon(byte[] exe)
        {
            try
            {
                ExeCursor? largest = null;
                foreach (var (type, _, at, _) in ResourcesOf(exe)?.Entries() ?? [])
                    if (type == IconType && DecodeBitmap(exe, at) is { } icon && icon.Width > (largest?.Width ?? 0)) largest = icon;
                return largest;
            }
            catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException or OverflowException)
            {
                return null;
            }
        }

        private static ExeCursor? Decode(byte[] exe, int at) => DecodeBitmap(exe, at + 4) is { } cursor ? cursor with { HotX = U16(exe, at), HotY = U16(exe, at + 2) } : null;

        /// <summary>A bitmap twice as high as the image: the colours and, over them, what is transparent.</summary>
        private static ExeCursor? DecodeBitmap(byte[] exe, int bitmap)
        {
            int palette = bitmap + (int)U32(exe, bitmap), width = (int)U32(exe, bitmap + 4), height = (int)U32(exe, bitmap + 8) / 2, bits = U16(exe, bitmap + 14);
            if (bits is not (1 or 4 or 8) || width is <= 0 or > 256 || height is <= 0 or > 256) return null;
            int colours = (int)U32(exe, bitmap + 32) is var used && used == 0 ? 1 << bits : used;
            int row = (width * bits + 31) / 32 * 4, maskRow = (width + 31) / 32 * 4, image = palette + colours * 4, mask = image + row * height;
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int line  = height - 1 - y; // from the bottom up
                    int index = exe[image + line * row + x * bits / 8] >> 8 - bits - x * bits % 8 & (1 << bits) - 1;
                    bool isClear = (exe[mask + line * maskRow + x / 8] >> 7 - x % 8 & 1) != 0;
                    int from = palette + index * 4, to = (y * width + x) * 4;
                    (pixels[to], pixels[to + 1], pixels[to + 2]) = (exe[from + 2], exe[from + 1], exe[from]);
                    pixels[to + 3] = isClear ? (byte)0 : byte.MaxValue;
                }
            return new ExeCursor(width, height, 0, 0, pixels);
        }

        private static int U16(byte[] from, int at)  => BinaryPrimitives.ReadUInt16LittleEndian(from.AsSpan(at));
        private static uint U32(byte[] from, int at) => BinaryPrimitives.ReadUInt32LittleEndian(from.AsSpan(at));
    }
}
