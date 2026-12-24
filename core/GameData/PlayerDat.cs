using System;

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

        public static byte[] CreateEmpty()
        {
            var data = new byte[FileSize];
            BitConverter.GetBytes(38).CopyTo(data, Offset38);
            BitConverter.GetBytes(35).CopyTo(data, Offset35);
            return data;
        }

        public static bool IsMissionCompleted(byte[] data, int missionId) =>
            missionId is >= 0 and < MissionCount
            && data.Length == FileSize
            && data[missionId * MissionSize + CompletedOffset] != 0;
    }
}
