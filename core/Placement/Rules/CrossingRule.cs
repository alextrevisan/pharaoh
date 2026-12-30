using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>The stages and the festival square go over the roads of a crossing, which stay under them.</summary>
    internal sealed class CrossingRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Site == Site.Crossing;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y)
        {
            var kind = tool.Kind!;
            bool crosses = VenueAt(site, kind.Type, x, y) != null && (kind.Type != BuildingCatalog.FestivalSquare || IsWideCrossing(site, x, y, kind.Size));
            return Construction.CellsOf(tool, x, y).Select(at => crosses && (site.HasRoad(at)
                ? site.IsRoadOrPreview(at) && (site.Map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) == 0 && !PlainEdge.Has(site.Map, at) : site.IsFree(tool, at.X, at.Y))).ToArray();
        }

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!IsFree(site, tool, north)) return BuildResult.WrongSite;
            foreach (var piece in VenueAt(site, tool.Kind!.Type, north.X, north.Y)!) site.Draft.PutSquare((north.X + piece.X, north.Y + piece.Y), piece.Size, piece.Image, piece.Terrain);
            return DoneFor(site, tool.Kind);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            (VenueAt(site, tool.Kind!.Type, x, y) ?? Venues.Usual(tool.Kind.Type)).Select(piece => (piece.X, piece.Y, piece.Image, piece.Size)).OrderBy(piece => piece.X + piece.Y);

        /// <summary>The parts of a venue over the roads that are there, or null if they do not cross as they should.</summary>
        private static VenuePiece[]? VenueAt(Construction site, int type, int x, int y) =>
            Venues.Plan(type, (column, row) => site.HasRoad((x + column, y + row)), (column, row) => site.Map.RandomAt(x + column, y + row));

        /// <summary>The roads through the middle of a square go on past at least three of its sides.</summary>
        private static bool IsWideCrossing(Construction site, int x, int y, int size)
        {
            int middle = size / 2;
            return new[] { (x + middle, y - 1), (x + middle, y + size), (x - 1, y + middle), (x + size, y + middle) }.Count(site.HasRoad) >= 3;
        }
    }
}
