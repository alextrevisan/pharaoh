using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement
{
    /// <summary>
    /// What is being changed in the map, which already shows it, and what the cells were like before. The cells are always in the order
    /// that they were written in, and those who hear of them depend on it.
    /// </summary>
    internal sealed class MapDraft(CityMap map)
    {
        private Dictionary<(int X, int Y), CityCell> _before = new();
        private readonly HashSet<(int X, int Y)> _touched = new(); // since the last time that someone asked

        public bool IsEmpty => _before.Count == 0;
        public bool Has((int X, int Y) at) => _before.ContainsKey(at);
        /// <summary>What was in the cells that changed.</summary>
        public IReadOnlyDictionary<(int X, int Y), CityCell> Before => _before;
        public IReadOnlyCollection<(int X, int Y)> Changed => _before.Keys;

        /// <summary>Puts something on the ground of a cell, which stays under it.</summary>
        public void Place((int X, int Y) at, Terrain what, GameImage image, byte edge = CityMap.SingleCell)
        {
            Split(at);
            var kept = map.TerrainAt(at.X, at.Y) & Construction.Kept;
            Write(at, new CityCell(map.NumberOf(image), edge, kept | what), remember: true);
        }

        /// <summary>The same with a piece of several cells. Those out of the map are left out.</summary>
        public void PutSquare((int X, int Y) corner, int size, GameImage image, Terrain what)
        {
            foreach (var at in Cells.Square(corner.X, corner.Y, size).Where(at => map.Contains(at.X, at.Y)))
                Place(at, what, image, CityMap.EdgeOf(at.X - corner.X, at.Y - corner.Y, size));
        }

        public void SetImage((int X, int Y) at, GameImage image) =>
            Write(at, map.CellAt(at.X, at.Y) with { Image = map.NumberOf(image) }, remember: true);

        /// <param name="remember">Whether the cell goes back to what it was with the others. What it was first counts.</param>
        public void Write((int X, int Y) at, CityCell cell, bool remember = false)
        {
            if (remember) _before.TryAdd(at, map.CellAt(at.X, at.Y));
            map.SetCell(at.X, at.Y, cell);
            _touched.Add(at);
        }

        /// <summary>Empty ground also comes in pieces of several cells; touching one splits them all.</summary>
        public void Split((int X, int Y) at)
        {
            var piece = PieceAt(at);
            if (piece.Length < 2) return;

            foreach (var part in piece)
                Write(part, (map.TerrainAt(part.X, part.Y) & Terrain.Water) != 0 ? Shore.WaterAt(map, part)
                    : new CityCell(map.NumberOf(Ground.For(map, part)), CityMap.SingleCell, map.TerrainAt(part.X, part.Y)), remember: true);
        }

        /// <summary>The cells covered by the same image as this one.</summary>
        public (int X, int Y)[] PieceAt((int X, int Y) at)
        {
            const int largest = 8;
            var cell = map.CellAt(at.X, at.Y);
            int left = at.X - cell.PieceX, top = at.Y - cell.PieceY;
            return Cells.Square(left, top, largest).Where(other =>
            {
                if (!map.Contains(other.X, other.Y)) return false;
                var part = map.CellAt(other.X, other.Y);
                return part.Image == cell.Image && part.PieceX == other.X - left && part.PieceY == other.Y - top;
            }).ToArray();
        }

        /// <summary>The cell changed from elsewhere, and what it has now is what it goes back to.</summary>
        public void Accept((int X, int Y) at)
        {
            if (Has(at)) _before[at] = map.CellAt(at.X, at.Y);
        }

        /// <summary>Everything goes back to what it was.</summary>
        public void Revert()
        {
            foreach (var (at, cell) in _before) Write(at, cell);
            _before.Clear();
        }

        /// <summary>Everything stays, and a new draft begins. What the cells were like goes to whoever may undo it.</summary>
        public Dictionary<(int X, int Y), CityCell> Keep()
        {
            var before = _before;
            _before = new();
            return before;
        }

        /// <summary>The cells written since the last time, even if they went back to what they were.</summary>
        public (int X, int Y)[] TakeTouched()
        {
            var cells = _touched.ToArray();
            _touched.Clear();
            return cells;
        }
    }
}
