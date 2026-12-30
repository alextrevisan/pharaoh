using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The cells of each monument before it is built, from where the mouse holds it. Their order matters: they come part by part,
    /// the door of an Alexandrian monument last, and the sphinx column by column.
    /// </summary>
    internal static class MonumentLayouts
    {
        // Laid out once: the mouse asks while it moves.
        private static readonly Dictionary<int, IReadOnlyList<(int X, int Y)>> Layouts = All().ToDictionary(each => each.Type,
            each => (IReadOnlyList<(int X, int Y)>)Array.AsReadOnly(each.Cells.ToArray()));

        public static bool Has(int type) => Layouts.ContainsKey(type);

        /// <summary>Null if the type is not a monument.</summary>
        public static IReadOnlyList<(int X, int Y)>? CellsOf(int type) => Layouts.GetValueOrDefault(type);

        private static IEnumerable<(int Type, IEnumerable<(int X, int Y)> Cells)> All()
        {
            foreach (var plan in MonumentPlan.All)
                yield return (plan.Type, from row in Enumerable.Range(-plan.Handle.Y, plan.Rows)
                                         from column in Enumerable.Range(-plan.Handle.X, plan.Columns)
                                         select (column, row));
            yield return (Sphinx.Type, Enumerable.Range(0, Sphinx.Pieces * Sphinx.PieceSize * Sphinx.PieceSize).Select(i => (i / Sphinx.PieceSize, i % Sphinx.PieceSize)));
            yield return (SunTemple.Type, Squares(SunTemple.Parts.Select(part => (part.X, part.Y, part.Size))));
            foreach (var mausoleum in Mausoleum.All) yield return (mausoleum.Type, Squares(Mausoleum.Parts.Select(part => (part.X, part.Y, part.Size))));
            foreach (var monument in AlexandrianMonument.All)
                yield return (monument.Type, Squares(monument.Parts).Concat(monument.OwnsDoor ? [monument.Door] : []));
            yield return (AbuSimbel.Type, Squares(AbuSimbel.Parts.Select(part => (part.X, part.Y, part.Size))));
            foreach (var tomb in RoyalTomb.All) yield return (tomb.Type, Squares(tomb.Parts.Select(part => (part.X, part.Y, part.Size))));
        }

        private static IEnumerable<(int X, int Y)> Squares(IEnumerable<(int X, int Y, int Size)> parts) =>
            parts.SelectMany(part => Enumerable.Range(0, part.Size * part.Size).Select(i => (part.X + i % part.Size, part.Y + i / part.Size)));
    }
}
