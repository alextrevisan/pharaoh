namespace Pharaoh.Core.GameData
{
    /// <summary>What requests and gifts may be about besides resources.</summary>
    public static class EventItems
    {
        public const int Deben = 36, Troops = 37;

        private const int OldDeben = 31, OldTroops = 32, FirstNewVersion = 160;

        /// <summary>The files from before the expansion number these two differently, because they have fewer resources.</summary>
        internal static void Renumber(byte[] events, int version)
        {
            if (version >= FirstNewVersion) return;
            foreach (var each in new EventList(events).All)
                if (each.Kind is EventKind.Request or EventKind.Gift)
                    each.ReplaceItems(item => item switch { OldDeben => Deben, OldTroops => Troops, _ => item });
        }
    }
}
