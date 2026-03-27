using System;
using System.Collections.Generic;
using System.IO;

namespace Pharaoh.VFS.Core.Formats.Util
{
    public class FileCache
    {
        private readonly Dictionary<string, DataBuffer> _streams = new Dictionary<string, DataBuffer>();
        public readonly string DirectoryPath;

        public FileCache(string directory)
        {
            DirectoryPath = directory;
        }

        public DataBuffer OpenMaybe(string filename)
        {
            try
            {
                return Open(filename);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
            }
            return null;
        }

        public DataBuffer Open(string filename)
        {
            if (_streams.TryGetValue(filename, out var buffer))
            {
                buffer.Reset();
                return buffer;
            }

            string fullPath = Path.Combine(DirectoryPath, filename);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"File not found: {fullPath}");
            }

            byte[] data = File.ReadAllBytes(fullPath);
            buffer = new DataBuffer(data);
            _streams[filename] = buffer;

            return buffer;
        }

        public void Cleanup()
        {
            _streams.Clear();
        }

        public static string[] SplitFilename(string name)
        {
            int last = name.LastIndexOf('.');
            if (last >= 0)
                return new[] { name.Substring(0, last), name.Substring(last + 1) };
            return new[] { name, "" };
        }
    }
}
