namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The dots of the minimap: 2x1 pixel drawings from Pharaoh_General, with variations picked by the random
    /// grid that comes in the map. Rule derived from comparisons with the original.
    /// </summary>
    public static class Minimap
    {
        private const int Desert     = 1759; // 8 variations
        private const int Water      = 1767; // 4, like the following ones
        private const int Tree       = 1771;
        private const int MarshWater = 1775;
        private const int Rock       = 1777;
        private const int Grass      = 1781;
        private const int Road       = 1785;
        private const int Black      = 2005;
        private const int Dune       = 2013;

        /// <summary>Number of the image in Pharaoh_General.</summary>
        public static int ImageOf(Terrain terrain, byte random)
        {
            int four = random & 3;
            bool Has(Terrain any) => (terrain & any) != 0;

            if (Has(Terrain.Unmapped)) return Black;
            if (Has(Terrain.Road)) return Road;
            if (Has(Terrain.Rock)) return Rock + four;
            if (Has(Terrain.Tree)) return Tree + four;
            if (Has(Terrain.Water)) return Water + four;
            // Half plant, half water, always with the same drawing.
            if (Has(Terrain.Marsh)) return (random & 4) == 0 ? Tree : MarshWater;
            if (Has(Terrain.Floodplain | Terrain.Meadow)) return Grass + four;
            if (Has(Terrain.Dune)) return Dune + four;
            return Desert + (random & 7);
        }
    }
}
