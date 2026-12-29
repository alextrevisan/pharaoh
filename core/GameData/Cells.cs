using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>The cells around and under things on the map.</summary>
    internal static class Cells
    {
        /// <summary>The four sides of a cell, from the north and clockwise. Never change it.</summary>
        public static readonly (int X, int Y)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        /// <summary>The cells of a square from its north corner, row by row.</summary>
        public static (int X, int Y)[] Square(int x, int y, int size)
        {
            var cells = new (int X, int Y)[size * size];
            for (int i = 0; i < cells.Length; i++) cells[i] = (x + i % size, y + i / size);
            return cells;
        }
    }

    internal static class Sequences
    {
        /// <summary>The first one, or null if there is none, even if the default of the type is a value of it.</summary>
        public static T? FirstOrNull<T>(this IEnumerable<T> items) where T : struct => items.Select(item => (T?)item).FirstOrDefault();
    }
}
