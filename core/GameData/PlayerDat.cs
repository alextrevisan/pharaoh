using System;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// Family progress (.dat of the original game), always 19,100 bytes:
    /// 100 blocks of 64 bytes, int 38, 100 names of 50 bytes, int 35, a 64-byte path, int,
    /// 100 scores of 76 bytes and 12 shorts.
    /// </summary>
    public static class PlayerDat
    {
        public const int FileSize = 19_100;

        private const int MissionCount = 100;
        private const int MissionSize = 64;
        private const int CompletedOffset = 60;
        private const int Offset38 = MissionCount * MissionSize;
        private const int Offset35 = Offset38 + 4 + MissionCount * 50;
        private const int ScoresOffset = Offset35 + 4 + 64 + 4;

        // The blocks go by step of campaign.txt: from here on, the choices without a mission move them from its number.
        private const int FirstShiftedMission = 8;

        public static byte[] CreateEmpty()
        {
            var data = new byte[FileSize];
            BitConverter.GetBytes(38).CopyTo(data, Offset38);
            BitConverter.GetBytes(35).CopyTo(data, Offset35);
            return data;
        }

        /// <summary>Marks the mission as won and keeps its best result. The original takes the mark from the result.</summary>
        public static void Complete(byte[] data, MissionResult result, string family)
        {
            if (data.Length != FileSize || result.Mission is < 0 or >= MissionCount) return;
            data[result.Mission * MissionSize + CompletedOffset] = 1;
            int at = ScoresOffset + result.Mission * HighScores.EntrySize;
            if (!HasRecord(data, result.Mission) || BitConverter.ToInt32(data, at) < result.Score) HighScores.Record(result, family).CopyTo(data, at);
        }

        public static bool IsMissionCompleted(byte[] data, int missionId) =>
            missionId is >= 0 and < MissionCount
            && data.Length == FileSize
            && (HasRecord(data, missionId) || missionId < FirstShiftedMission && data[missionId * MissionSize + CompletedOffset] != 0);

        private static bool HasRecord(byte[] data, int missionId) =>
            BitConverter.ToInt32(data, ScoresOffset + missionId * HighScores.EntrySize + HighScores.WonOffset) != 0;
    }
}
