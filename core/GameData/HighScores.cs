using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    public record ScoreEntry(int Score, int MissionId, string Family, int Months, int Difficulty);

    /// <summary>highscore.jas: up to 100 records of 76 bytes.</summary>
    public static class HighScores
    {
        internal const int EntrySize = 76, WonOffset = 72;
        private const int MaxEntries = 100, NameSize = 32;

        /// <summary>The records with one more in its place, from the highest score down.</summary>
        public static byte[] Add(byte[] data, MissionResult result, string family)
        {
            var records = data.Chunk(EntrySize).Where(record => record.Length == EntrySize && BitConverter.ToInt32(record) > 0)
                .Append(Record(result, family)).OrderByDescending(record => BitConverter.ToInt32(record)).Take(MaxEntries);
            var all = new byte[EntrySize * MaxEntries];
            int at  = 0;
            foreach (var record in records)
            {
                record.CopyTo(all, at);
                at += EntrySize;
            }
            return all;
        }

        internal static byte[] Record(MissionResult result, string family)
        {
            var record = new byte[EntrySize];
            Encoding.Latin1.GetBytes(family).AsSpan(0, Math.Min(family.Length, NameSize - 1)).CopyTo(record.AsSpan(8));
            foreach (var (at, value) in new[]
                     {
                         (0, result.Score), (4, result.Mission), (48, result.Kingdom), (52, result.Population), (56, result.Funds),
                         (60, result.Months), (64, result.Difficulty), (WonOffset, 1),
                     })
                BitConverter.TryWriteBytes(record.AsSpan(at), value);
            return record;
        }

        public static ScoreEntry[] Parse(byte[] data)
        {
            var entries = new List<ScoreEntry>();
            for (int at = 0; at + EntrySize <= data.Length && at < EntrySize * MaxEntries; at += EntrySize)
            {
                int score = BitConverter.ToInt32(data, at);
                if (score <= 0) continue;

                string family = Encoding.Latin1.GetString(data, at + 8, 32).Split('\0')[0];
                entries.Add(new ScoreEntry(score, BitConverter.ToInt32(data, at + 4), family,
                    BitConverter.ToInt32(data, at + 60), BitConverter.ToInt32(data, at + 64)));
            }
            return entries.OrderByDescending(e => e.Score).ToArray();
        }
    }
}
