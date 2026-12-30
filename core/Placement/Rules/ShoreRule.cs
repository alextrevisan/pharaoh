using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>Docks and wharves have one side in the water, and most need ships to come to them. The landings of a ferry also need one another.</summary>
    internal sealed class ShoreRule : PlacementRule
    {
        // Some of the water of the river has it, and nothing that can be seen.
        private const Terrain AtSea = (Terrain)0x4000000;

        public override bool Handles(BuildingKind kind) => kind.Site == Site.Shore;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y)
        {
            var kind  = tool.Kind!;
            var cells = Construction.CellsOf(tool, x, y).ToArray();
            if (kind.Type == BuildingCatalog.Ferry)
            {
                bool mayLand = site.Ferries.MayLand(kind, (x, y), cells);
                return cells.Select(_ => mayLand).ToArray();
            }
            return FreeCells(site, tool, cells, Shore.SideAt(site.Map, x, y, kind.Size) != null);
        }

        /// <summary>Each cell is free if the place is right and it has nothing but water, or if the building is being shown.</summary>
        internal static bool[] FreeCells(Construction site, BuildTool tool, (int X, int Y)[] cells, bool isRight)
        {
            bool isShown = site.IsShown(tool);
            return cells.Select(at => isShown || isRight && HasNothing(site.InTheWay(tool, at.X, at.Y)) && !site.Rules.IsOccupied(at.X, at.Y)).ToArray();
        }

        public override BuildResult? WhyNot(Construction site, BuildTool tool, int x, int y) =>
            tool.Kind!.Type is BuildingCatalog.FishingWharf or BuildingCatalog.Ferry || CanReach(site, Shore.BerthOf(site.Map, x, y, tool.Kind.Size)) ? null : BuildResult.NoRiver;

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            var kind  = tool.Kind!;
            var cells = Construction.CellsOf(tool, north.X, north.Y).ToArray();
            if (kind.Type == BuildingCatalog.Ferry) return site.Ferries.Place(kind, north, cells);
            if (Shore.SideAt(site.Map, north.X, north.Y, kind.Size) is not { } side) return BuildResult.WrongSite;
            if (WhyNot(site, tool, north.X, north.Y) is { } reason) return reason;
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            Put(site, cells, Shore.ImageOf(kind.Type, side), kind.Size);
            return DoneFor(site, kind);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            [(0, 0, Shore.ImageOf(tool.Kind!.Type, site.Map.Contains(x, y) ? Shore.SideAt(site.Map, x, y, tool.Kind.Size) ?? 0 : 0), tool.Kind.Size)];

        /// <summary>There is only ground or water.</summary>
        internal static bool HasNothing(Terrain terrain) => (terrain & ~(Ground.Free | Terrain.Water | AtSea)) == 0;

        /// <summary>The water stays under the building.</summary>
        internal static void Put(Construction site, (int X, int Y)[] cells, GameImage image, int size)
        {
            var north = cells[0];
            foreach (var at in cells)
                site.Draft.Place(at, Terrain.Building | site.Map.TerrainAt(at.X, at.Y) & Terrain.Water, image, CityMap.EdgeOf(at.X - north.X, at.Y - north.Y, size));
        }

        private static bool CanReach(Construction site, (int X, int Y)? berth) => site.RiverEntry is not { } entry
            || berth is { } at && Paths.DistancesFrom(site.Map, entry, site.Map.CanSail)[at.X, at.Y] > 0;
    }
}
