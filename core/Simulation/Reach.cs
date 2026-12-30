using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

namespace Pharaoh.Core.Simulation
{
    public enum ReachKind { Pleasant, Unpleasant, Water }

    /// <summary>A cell that a building changes from where it is. The strength is how much more or less pleasant it gets.</summary>
    public readonly record struct ReachedCell(int X, int Y, ReachKind Kind, int Strength = 0);

    /// <summary>What a building would change around it, to show before it is there. The original does not.</summary>
    internal static class Reach
    {
        private static readonly HashSet<int> GivesWater = [BuildingCatalog.Well, BuildingCatalog.Ditch, BuildingCatalog.WaterLift];

        public static IReadOnlyList<ReachedCell> Of(CityScene scene, BuildTool tool, int x, int y)
        {
            if (tool.Kind is not { } kind) return [];
            if (GivesWater.Contains(kind.Type)) return Around(x, y, kind.Size, Services.WellReach).Where(IsInside).Select(at => new ReachedCell(at.X, at.Y, ReachKind.Water)).ToArray();

            var values = new Dictionary<(int X, int Y), int>();
            foreach (var (part, at, size) in PartsOf(scene.Map, kind, x, y))
                foreach (var (cell, value) in Desirability.Rings(at.X, at.Y, size, Desirability.ModelOf(scene.Models, part)).Where(each => IsInside(each.At)))
                    values[cell] = values.GetValueOrDefault(cell) + value;
            return values.Where(each => each.Value != 0)
                .Select(each => new ReachedCell(each.Key.X, each.Key.Y, each.Value > 0 ? ReachKind.Pleasant : ReachKind.Unpleasant, Math.Abs(each.Value))).ToArray();

            bool IsInside((int X, int Y) at) => scene.Map.Contains(at.X, at.Y);
        }

        private static IEnumerable<(int X, int Y)> Around(int x, int y, int size, int reach) =>
            from row in Enumerable.Range(y - reach, size + 2 * reach)
            from column in Enumerable.Range(x - reach, size + 2 * reach)
            where row < y || row >= y + size || column < x || column >= x + size
            select (column, row);

        /// <summary>The buildings that this one is made of, as the city counts them. None for those too large or too special to tell.</summary>
        private static IEnumerable<(int Type, (int X, int Y) At, int Size)> PartsOf(CityMap map, BuildingKind kind, int x, int y)
        {
            if (kind.IsMonument || Forts.Has(kind.Type) || TempleComplex.Has(kind.Type) || TempleComplex.IsUpgrade(kind.Type) || Obelisk.OfType(kind.Type) != null
                || kind.Site is Site.River or Site.Road || kind.Type is BuildingCatalog.Gatehouse or BuildingCatalog.Wall) return [];
            if (Venues.Has(kind.Type))
                return (Venues.Plan(kind.Type, (column, row) => map.Contains(x + column, y + row) && (map.TerrainAt(x + column, y + row) & Terrain.Road) != 0) ?? Venues.Usual(kind.Type))
                    .Where(piece => piece.Stage != 0 || (piece.Terrain & Terrain.Garden) != 0).Select(piece => (piece.Stage != 0 ? piece.Stage : BuildingCatalog.Garden, (x + piece.X, y + piece.Y), piece.Size));
            if (kind.Type == BuildingCatalog.StorageYard)
                return Enumerable.Range(0, kind.Size * kind.Size).Select(i => (i == 0 ? kind.Type : BuildingCatalog.StorageSpace, (x + i % kind.Size, y + i / kind.Size), 1));
            return [(kind.Type, (x, y), kind.Size)];
        }
    }
}
