using System;
using System.IO;
using System.Text;

namespace Pharaoh.Core.Formats
{
    public struct Sg2Header
    {
        public uint Id;
        public uint Version;
        public uint NumSprites;
        public uint NumImages;
        public uint FileSize;
    }

    public class Sg2Reader
    {
        private string _filePath;

        public Sg2Reader(string filePath)
        {
            _filePath = filePath;
        }

        public bool Validate()
        {
            if (!File.Exists(_filePath))
            {
                // Em um Core, poderíamos lançar uma exceção personalizada ou usar um logger injetado
                Console.Error.WriteLine($"Arquivo não encontrado: {_filePath}");
                return false;
            }

            using (var reader = new BinaryReader(File.OpenRead(_filePath)))
            {
                try
                {
                    var id = reader.ReadUInt32();
                    // O ID do Pharaoh/Augustus geralmente é algo como 'SG2\0'
                    Console.WriteLine($"SG2 ID lido: {id:X}");
                    return true;
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"Erro ao ler SG2: {e.Message}");
                    return false;
                }
            }
        }

        // TODO: Implementar a leitura dos registros de sprite individuais de forma pura (byte arrays/pixel data)
    }
}
