using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    /// <summary>The .eng files. The original reads these, and only some copies of the game also have the .txt files that they were made from.</summary>
    public static class CompiledTexts
    {
        private const string TextMark = "Pharaoh textfile", MessageMark = "Pharaoh MM file.";
        private const int Sections = 1000, Messages = 1000, MessageSize = 80, FirstText = 28;
        // Places of the title, the line under it and the main text, among the numbers of a message.
        private static readonly int[] Parts = [10, 11, 12];

        static CompiledTexts() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        /// <summary>That of the original, which has a few letters more than Latin-1.</summary>
        public static Encoding Letters => Encoding.GetEncoding(1252);

        /// <summary>The lines of each section of Pharaoh_Text.eng, or null if it is not one.</summary>
        public static Dictionary<int, string[]>? ReadSections(byte[] file)
        {
            const int header = 28, texts = header + Sections * 8;
            if (file.Length < texts || !Starts(file, TextMark)) return null;
            var starts = Enumerable.Range(0, Sections).Where(i => BitConverter.ToInt32(file, header + i * 8 + 4) != 0)
                .Select(i => (Number: i, Start: texts + BitConverter.ToInt32(file, header + i * 8))).ToArray();
            var ends = starts.Select(section => section.Start).Append(file.Length).Distinct().Order().ToArray();
            return starts.Where(section => section.Start < file.Length).ToDictionary(section => section.Number, section =>
            {
                int end = ends.First(each => each > section.Start);
                return Letters.GetString(file, section.Start, end - section.Start).TrimEnd('\0').Split('\0');
            });
        }

        /// <summary>The title, the line under it and the main text of each message of Pharaoh_MM.eng, or null if it is not one.</summary>
        public static Dictionary<int, string[]>? ReadMessages(byte[] file)
        {
            const int header = 24, texts = header + Messages * MessageSize;
            if (file.Length < texts || !Starts(file, MessageMark)) return null;
            return Enumerable.Range(0, Messages).Select(i => (Number: i, Texts: Parts.Select(part => TextAt(BitConverter.ToInt32(file, header + i * MessageSize + FirstText + part * 4))).ToArray()))
                .Where(message => message.Texts.Any(text => text.Length > 0)).ToDictionary(message => message.Number, message => message.Texts);

            string TextAt(int offset)
            {
                int start = texts + offset, end = offset <= 0 || start >= file.Length ? -1 : Array.IndexOf(file, (byte)0, start);
                return end < 0 ? string.Empty : Letters.GetString(file, start, end - start);
            }
        }

        private static bool Starts(byte[] file, string mark) => Encoding.ASCII.GetString(file, 0, mark.Length) == mark;
    }
}
