using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Pharaoh.Core.Formats
{
    // Estrutura de metadados de cada sprite (72 bytes no Pharaoh)
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct SgRecord
    {
        public uint Offset;
        public uint Length;
        public uint UncompressedLength;
        public uint Width; // No Pharaoh é uint, no Caesar era ushort + padding
        public uint Height;
        public ushort Type;
        public ushort Flags;
        public short OffsetX;
        public short OffsetY;
        public ushort Unknown1;
        public ushort Unknown2;
        public byte TransparentColor;
        public byte Reserved1;
        public ushort Reserved2;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 28)]
        public byte[] Reserved3;
    }

    public class Sg2Reader
    {
        public SgHeader Header { get; private set; }
        public List<SgRecord> Records { get; private set; } = new List<SgRecord>();

        private string _filePath;

        public Sg2Reader(string filePath)
        {
            _filePath = filePath;
        }

        public bool Load()
        {
            if (!File.Exists(_filePath)) return false;

            using (var stream = File.OpenRead(_filePath))
            using (var reader = new BinaryReader(stream))
            {
                // Ler Cabeçalho
                Header = new SgHeader
                {
                    ID = reader.ReadUInt32(),
                    Version = reader.ReadUInt32(),
                    NumRecords = reader.ReadUInt32(),
                    NumImages = reader.ReadUInt32(),
                    FileSize = reader.ReadUInt32()
                };

                // Ler Registros
                int recordSize = Marshal.SizeOf<SgRecord>();
                for (int i = 0; i < Header.NumRecords; i++)
                {
                    byte[] buffer = reader.ReadBytes(recordSize);
                    if (buffer.Length < recordSize) break;

                    GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                    try
                    {
                        var record = Marshal.PtrToStructure<SgRecord>(handle.AddrOfPinnedObject());
                        Records.Add(record);
                    }
                    finally
                    {
                        handle.Free();
                    }
                }
            }
            return true;
        }
    }

    public struct SgHeader
    {
        public uint ID;
        public uint Version;
        public uint NumRecords;
        public uint NumImages;
        public uint FileSize;
    }
}
