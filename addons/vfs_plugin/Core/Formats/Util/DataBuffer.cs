using System;
using System.Buffers.Binary;
using System.Text;

namespace Pharaoh.VFS.Core.Formats.Util
{
    public class DataBuffer
    {
        private readonly byte[] _data;
        private int _position;

        public DataBuffer(byte[] data)
        {
            _data = data;
            _position = 0;
        }

        public int ReadInt()
        {
            int val = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(_position));
            _position += 4;
            return val;
        }

        public int ReadUShort()
        {
            ushort val = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(_position));
            _position += 2;
            return val;
        }

        public short ReadShort()
        {
            short val = BinaryPrimitives.ReadInt16LittleEndian(_data.AsSpan(_position));
            _position += 2;
            return val;
        }

        public byte ReadUByte()
        {
            return _data[_position++];
        }

        public int GetInt(int position)
        {
            return BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(position));
        }

        public int GetUShort(int position)
        {
            return BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(position));
        }

        public byte GetByte(int position)
        {
            return _data[position];
        }

        public byte Get(int position)
        {
            return _data[position];
        }

        public string ReadString(int len)
        {
            int actualLen = 0;
            for (int i = 0; i < len; i++)
            {
                if (_data[_position + i] == 0) break;
                actualLen++;
            }

            string result = Encoding.UTF8.GetString(_data, _position, actualLen).Trim();
            _position += len;
            return result;
        }

        public void Seek(int pos)
        {
            _position = pos;
        }

        public void Skip(int num)
        {
            _position += num;
        }

        public int Position => _position;

        public byte[] ReadUBytes(int n)
        {
            byte[] ubytes = new byte[n];
            Array.Copy(_data, _position, ubytes, 0, n);
            _position += n;
            return ubytes;
        }

        public byte[] ReadBytes(int n)
        {
            return ReadUBytes(n);
        }

        public ushort[] ReadUShorts(int n)
        {
            ushort[] vals = new ushort[n];
            for (int i = 0; i < n; i++)
            {
                vals[i] = (ushort)ReadUShort();
            }
            return vals;
        }

        public short[] ReadShorts(int n)
        {
            short[] vals = new short[n];
            for (int i = 0; i < n; i++)
            {
                vals[i] = ReadShort();
            }
            return vals;
        }

        public int Size()
        {
            return _data.Length;
        }

        public DataBuffer Extract(int offset, int length)
        {
            if (length == -1)
            {
                length = _data.Length - offset;
            }
            byte[] slice = new byte[length];
            Array.Copy(_data, offset, slice, 0, length);
            return new DataBuffer(slice);
        }

        public void Reset()
        {
            _position = 0;
        }
    }
}
