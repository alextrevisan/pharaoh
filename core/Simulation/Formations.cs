using System;

namespace Pharaoh.Core.Simulation
{
    /// <summary>How a company stands, with the numbers that the original saves.</summary>
    public enum Formation { Nearby, Column, Row, LooseRow, LooseColumn, Charge = 6, Horde = 8, MopUp = 15 }

    /// <summary>Where each soldier of a company stands, from its middle.</summary>
    internal static class Formations
    {
        private static readonly (int X, int Y)[] Block =
            [(0, 0), (1, 0), (0, 1), (1, 1), (-1, 0), (-1, 1), (0, -1), (1, -1), (-1, -1), (2, -1), (2, 0), (2, 1), (0, 2), (1, 2), (-1, 2), (2, 2)];
        private static readonly (int X, int Y)[] Column =
            [(0, 0), (0, 1), (-1, 0), (1, 0), (-1, 1), (1, 1), (-2, 0), (-2, 1), (2, 0), (2, 1), (-3, 0), (-3, 1), (3, 0), (3, 1), (-4, 0), (-4, 1)];
        private static readonly (int X, int Y)[] Row =
            [(0, 0), (0, -1), (0, 1), (1, 0), (1, -1), (1, 1), (0, -2), (1, -2), (0, 2), (1, 2), (0, -3), (1, -3), (0, 3), (1, 3), (0, -4), (1, -4)];
        private static readonly (int X, int Y)[] LooseRow =
            [(0, 0), (2, 0), (-2, 0), (1, 1), (-1, 1), (3, 1), (-3, 1), (4, 0), (-4, 0), (5, 1), (6, 0), (-5, 1), (-6, 0), (7, 1), (8, 0), (-7, 1)];
        private static readonly (int X, int Y)[] LooseColumn =
            [(0, 0), (0, -2), (0, 2), (1, -1), (1, 1), (1, -3), (1, 3), (0, -4), (0, 4), (1, -5), (0, -6), (1, 5), (0, 6), (1, -7), (0, -8), (1, 7)];
        private static readonly (int X, int Y)[] Horde =
            [(0, 0), (1, -1), (0, 1), (0, 0), (1, 0), (-1, 1), (2, 1), (-1, -1), (1, -1), (0, 1), (1, 0), (0, 2), (1, 1), (-1, 1), (1, -2), (-1, 1)];
        // Chariots leave room between their two lines.
        private static readonly (int X, int Y)[] ChariotColumn =
            [(0, 0), (0, 2), (-1, 0), (1, 0), (-1, 2), (1, 2), (-2, 0), (-2, 2), (2, 0), (2, 2), (-3, 0), (-3, 2), (3, 0), (3, 2), (-4, 0), (-4, 2)];
        private static readonly (int X, int Y)[] ChariotRow =
            [(0, 0), (0, -1), (0, 1), (2, 0), (2, -1), (2, 1), (0, -2), (2, -2), (0, 2), (2, 2), (0, -3), (2, -3), (0, 3), (2, 3), (0, -4), (2, -4)];

        /// <summary>At rest in the ground of the fort, in the order soldiers take the places.</summary>
        public static readonly (int X, int Y)[] AtRest =
            [(0, 0), (1, 0), (0, 1), (1, 1), (2, 0), (2, 1), (1, 2), (0, 2), (2, 2), (3, 0), (3, 1), (3, 2), (1, 3), (2, 3), (0, 3), (3, 3)];

        public static (int X, int Y) PlaceOf(Formation formation, int type, int soldier)
        {
            bool hasChariots = type is Army.Charioteer;
            var places = formation switch
            {
                Formation.Column      => hasChariots ? ChariotColumn : Column,
                Formation.Row         => hasChariots ? ChariotRow : Row,
                Formation.LooseRow    => LooseRow,
                Formation.LooseColumn => LooseColumn,
                Formation.Horde       => Horde,
                Formation.Charge or Formation.MopUp => AtRest,
                _                     => Block,
            };
            return places[Math.Max(0, soldier) % places.Length];
        }
    }
}
