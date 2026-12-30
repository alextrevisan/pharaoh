using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The monuments that are only drawn from their front. When the player looks at them from behind, the original puts each of
    /// their parts in the place of the one across the middle.
    /// </summary>
    public sealed class Reversals
    {
        /// <summary>Nothing is out of its place.</summary>
        public static readonly Reversals None = new(null, []);

        private readonly (int X, int Y, int Width, int Height)[] _areas;
        private readonly SavedCity? _city;
        private Reversals(SavedCity? city, (int X, int Y, int Width, int Height)[] areas) => (_city, _areas) = (city, areas);

        public static Reversals Of(SavedCity city, int turn) => turn == 0 ? None : new(city, AreasOf(city, turn).ToArray());

        private static IEnumerable<(int X, int Y, int Width, int Height)> AreasOf(SavedCity city, int turn)
        {
            const int margin = 2, length = 22, width = 8; // of a mausoleum
            foreach (var building in city.Buildings())
                if (building is { Type: BuildingCatalog.Mausoleum, Level: 0 })
                {
                    if (!building.IsMausoleumTurned && turn is 1 or 2) yield return (building.X - margin, building.Y - margin, length, width);
                    else if (building.IsMausoleumTurned && turn is 2 or 3) yield return (building.X - margin, building.Y - margin, width, length);
                }
                else if (building.Type == Sphinx.Type && Sphinx.PieceOf(building.Level) == 0 && turn is 1 or 2)
                    yield return AreaOfSphinx(building);
                else if (building is { Type: BuildingCatalog.GreatLibrary, Level: 0 } && turn is 2 or 3)
                    yield return AreaOfLibrary(building);
        }

        /// <param name="first">Its first piece.</param>
        internal static (int X, int Y, int Width, int Height) AreaOfSphinx(Building first) => (first.X, first.Y, Sphinx.Pieces * Sphinx.PieceSize, Sphinx.PieceSize);

        /// <param name="any">Any of its parts.</param>
        internal static (int X, int Y, int Width, int Height) AreaOfLibrary(Building any)
        {
            var parts = AlexandrianMonument.Library.Parts;
            var (left, top) = (parts.Min(part => part.X), parts.Min(part => part.Y));
            return (any.X - parts[any.Level].X + left, any.Y - parts[any.Level].Y + top,
                parts.Max(part => part.X + part.Size) - left, parts.Max(part => part.Y + part.Size) - top);
        }

        private bool IsOfMonument(int x, int y) => _city!.BuildingAt(x, y) is not 0 and var id
            && _city.Building(id).Type is BuildingCatalog.Mausoleum or Sphinx.Type or BuildingCatalog.GreatLibrary;
        private bool IsBare(int x, int y) => _city!.Map.ImageAt(x, y) is { Archive: "Pharaoh_Terrain" };

        /// <summary>Where the cell is shown. The ground around a monument, and in it, stays where it is.</summary>
        public (int X, int Y) PlaceOf(int x, int y)
        {
            foreach (var area in _areas)
                if (x >= area.X && y >= area.Y && x < area.X + area.Width && y < area.Y + area.Height && IsOfMonument(x, y))
                {
                    var across = (X: 2 * area.X + area.Width - 1 - x, Y: 2 * area.Y + area.Height - 1 - y);
                    return IsBare(x, y) && IsBare(across.X, across.Y) ? (x, y) : across;
                }
            return (x, y);
        }

        /// <summary>The cell of the map that has a piece at its left in the view, for a piece that goes from this one, at its left in the map.</summary>
        public (int X, int Y) LeftOf(int x, int y, int size, int turn)
        {
            var place = PlaceOf(x, y);
            // The left corner is now the right one.
            return place == (x, y) || _areas.Length == 0 ? Turning.LeftOf(x, y, size, turn) : Turning.LeftOf(place.X - size + 1, place.Y + size - 1, size, turn);
        }
    }
}
