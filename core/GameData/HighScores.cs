using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Pharaoh.Core.GameData
{
    public record ScoreEntry(int Score, int MissionId, string Family, int Months, int Difficulty);

    /// <summary>highscore.jas: up to 100 records of 76 bytes.</summary>
    public static class HighScores
    {
        private const int EntrySize = 76;
        private const int MaxEntries = 100;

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
