using System;
using System.Buffers.Binary;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Counts over the event chunk of a scenario, used to rate it.</summary>
    public static class ScenarioEvents
    {
        public const int Size = 4 + MaxEvents * RecordSize + 24;

        private const int MaxEvents     = 150;
        private const int RecordSize    = 124;
        private const int MaxChainDepth = 7;

        private const byte Request            = 1;
        private const byte Invasion           = 2;
        private const byte RequestWithRefusal = 0x17;

        private const int OnlyByEvent   = 1;
        private const int KingdomFavour = 16;

        // Where the record stores the next event, depending on the outcome.
        private const int OnComplete = 36, OnRefusal = 38, OnTooLate = 82, OnDefeat = 84;

        /// <summary>Invasions of the scenario, without those that only come as punishment for losing the kingdom's favor.</summary>
        public static int CountInvasions(byte[] events)
        {
            int count = Count(events);
            var punishments = new bool[count];
            for (int i = 0; i < count; i++)
                if ((Trigger(events, i) & KingdomFavour) != 0)
                    MarkChain(events, i, punishments, 1);
            return Enumerable.Range(0, count).Count(i => Type(events, i) == Invasion && !punishments[i]);
        }

        /// <summary>Requests of the scenario. The original does not count the first event.</summary>
        public static int CountRequests(byte[] events) =>
            Enumerable.Range(0, Count(events)).Skip(1).Count(i => Type(events, i) == Request);

        private static void MarkChain(byte[] events, int index, bool[] marked, int depth)
        {
            // The original's limit also ends chains that loop.
            if (depth >= MaxChainDepth) return;
            marked[index] = true;

            void Follow(int field)
            {
                int next = Short(events, index, field);
                if (next >= 0 && next < marked.Length && next != index && (Trigger(events, next) & OnlyByEvent) != 0)
                    MarkChain(events, next, marked, depth + 1);
            }

            byte type = Type(events, index);
            Follow(OnComplete);
            if (type is Request or RequestWithRefusal)
            {
                Follow(OnRefusal);
                Follow(OnTooLate);
            }
            if (type == Request && events[At(index) + 96] is 1 or 2) Follow(OnDefeat);
        }

        private static int Count(byte[] events) =>
            Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(events), 0, MaxEvents);

        private static int At(int index) => 4 + index * RecordSize;
        private static byte Type(byte[] events, int index) => events[At(index) + 2];
        private static int Trigger(byte[] events, int index) => BinaryPrimitives.ReadInt32LittleEndian(events.AsSpan(At(index) + 40));
        private static int Short(byte[] events, int index, int field) => BinaryPrimitives.ReadInt16LittleEndian(events.AsSpan(At(index) + field));
    }
}
