using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How tall the panel that tells about something is, in pixels.</summary>
    internal static class PanelSizes
    {
        private const int Block = 16;
        public const int Usual = 22 * Block, Small = 16 * Block, Ditch = 14 * Block;
        private const int Well = 14 * Block, Venue = 18 * Block, Bandstand = 19 * Block, Farm = 24 * Block;

        private static readonly HashSet<int> SmallOnes =
        [
            34, 35, 36, 37, 41, 42, 43, 46, 47, 49, 51, 53, 55, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 74, 75, 76, 77, 78, 79, 80, 81, 86, 87, 88, 89, 90,
            93, 94, 95, 98, 99, 110, 111, 112, 113, 114, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 170, 171, 172, 177, 178, 179, 180, 181, 182, 185, 186, 187, 188, 189, 190,
            192, 200, 201, 202, 203, 204, 205, 206, 209, 231, 232, 233,
        ];

        public static int Of(int type) => type switch
        {
            BuildingCatalog.Bandstand => Bandstand,
            BuildingCatalog.Well      => Well,
            BuildingCatalog.Booth or BuildingCatalog.SenetHouse or BuildingCatalog.Pavilion or BuildingCatalog.Zoo or BuildingCatalog.Granary or 84 or 85 or 191 => Venue,
            _ when BuildingCatalog.IsFarm(type) => Farm,
            _ => SmallOnes.Contains(type) ? Small : Usual,
        };
    }
}
