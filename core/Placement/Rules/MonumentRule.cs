using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>The great monuments of open ground. What is put is only their site, which costs nothing: stakes, and what is there from the start.</summary>
    internal sealed class MonumentRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => MonumentPlan.OfType(kind.Type) != null || Mausoleum.OfType(kind.Type) != null || kind.Type is SunTemple.Type or Sphinx.Type;

        /// <summary>With those of the causeway of a pyramid, if it has one and there is room for it.</summary>
        public override IEnumerable<(int X, int Y)> SiteOf(Construction site, BuildTool tool, int x, int y) =>
            CausewayOf(tool) is { } start ? Construction.CellsOf(tool, x, y).Concat(CellsOf(WayFrom(site, start, x, y) ?? [])) : base.SiteOf(site, tool, x, y);

        /// <summary>A pyramid with a causeway goes nowhere if there is no way to the water.</summary>
        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y)
        {
            if (CausewayOf(tool) is not { } start) return AreFree(site, tool, x, y);
            var cells = Construction.CellsOf(tool, x, y);
            if (WayFrom(site, start, x, y) is not { } way) return new bool[cells.Count()];
            return [.. cells.Select(at => site.IsShown(tool, at) || site.IsFree(tool, at.X, at.Y)), .. CellsOf(way).Select(_ => true)];
        }

        public override BuildResult? WhyNot(Construction site, BuildTool tool, int x, int y) =>
            tool.Kind!.Type == SunTemple.Type ? site.Rules.WhyNoSunTemple()
            : Mausoleum.OfType(tool.Kind.Type) != null && !site.Rules.HasSandstoneForMausoleum ? BuildResult.NoSandstoneForMausoleum : null;

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            // Not all of FreeCells: that there is no way to the water is known after the way in.
            if (!AreFree(site, tool, north.X, north.Y).All(isFree => isFree)) return BuildResult.Blocked;
            if (WhyNot(site, tool, north.X, north.Y) is { } reason) return reason;
            if (MonumentPlan.OfType(tool.Kind!.Type) is { } plan) return PlaceStakes(site, tool, plan, north);
            if (tool.Kind.Type == SunTemple.Type) PlaceSunTemple(site, north);
            else if (tool.Kind.Type == Sphinx.Type)
                for (int i = 0; i < Sphinx.Pieces; i++) site.Draft.PutSquare((north.X + i * Sphinx.PieceSize, north.Y), Sphinx.PieceSize, Sphinx.OnSite(i), Terrain.Building);
            else PlaceMausoleum(site, north);
            return BuildResult.Done;
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            Mausoleum.OfType(tool.Kind!.Type) is { } mausoleum ? Mausoleum.Parts.Take(Mausoleum.Pieces).Select((part, piece) => (part.X, part.Y, mausoleum.PieceAt(piece, 0), part.Size))
                : base.GhostOf(site, tool, x, y);

        // From where the mouse holds the pyramid.
        private static (int X, int Y)? CausewayOf(BuildTool tool) =>
            MonumentPlan.OfType(tool.Kind!.Type) is Pyramid { Causeway: { } start } plan ? (start.X - plan.Handle.X, start.Y - plan.Handle.Y) : null;

        private static IReadOnlyList<((int X, int Y) At, int Type)>? WayFrom(Construction site, (int X, int Y) start, int x, int y) => Causeway.Find(site.Map, (x + start.X, y + start.Y));

        private static IEnumerable<(int X, int Y)> CellsOf(IEnumerable<((int X, int Y) At, int Type)> way) => way.SelectMany(piece => Causeway.CellsOf(piece.At));

        /// <summary>
        /// A monument starts as stakes in the corners of the site, whose ground stays as it is, and planks beside it,
        /// where people come in.
        /// </summary>
        private static BuildResult PlaceStakes(Construction site, BuildTool tool, MonumentPlan plan, (int X, int Y) handle)
        {
            var cells = Construction.CellsOf(tool, handle.X, handle.Y).ToArray();
            var (west, north) = cells[0];
            var (east, south) = cells[^1];
            var around = Enumerable.Range(west, east - west + 1).Select(x => (X: x, Y: south + 1)).Prepend((X: west + plan.EntryColumn, Y: south + 1))
                .Concat(Enumerable.Range(north, south - north + 1).Reverse().Select(y => (X: west - 1, Y: y)))
                .Concat(Enumerable.Range(west, east - west + 1).Select(x => (X: x, Y: north - 1)))
                .Concat(Enumerable.Range(north, south - north + 1).Select(y => (X: east + 1, Y: y)));
            if (around.Where(at => site.IsFree(tool, at.X, at.Y)).FirstOrNull() is not { } entry) return BuildResult.Blocked;

            if (CausewayOf(tool) is { } start)
            {
                if (WayFrom(site, start, handle.X, handle.Y) is not { } way) return BuildResult.NoWayToWater;
                foreach (var (corner, type) in way) MarkPiece(site, plan, corner, type);
            }

            site.Draft.Place(entry, Terrain.Building | Terrain.Road, MonumentPlan.Entry);
            foreach (var at in cells)
            {
                site.Draft.Split(at);
                site.Draft.Place(at, Terrain.Building | Terrain.OpenSite, plan.IsCorner(at.X - west, at.Y - north) ? plan.Stake : site.Map.ImageAt(at.X, at.Y)!.Value);
            }
            return BuildResult.Done;
        }

        /// <summary>The pieces at both ends of a causeway have stakes on the ground, and the others nothing to see.</summary>
        private static void MarkPiece(Construction site, MonumentPlan plan, (int X, int Y) corner, int type)
        {
            foreach (var at in Causeway.CellsOf(corner))
            {
                bool isInWater = (site.Map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;
                if (!isInWater) site.Draft.Split(at);
                var cell = site.Map.CellAt(at.X, at.Y);
                if (!isInWater && type != Causeway.Road) cell = cell with { Image = site.Map.NumberOf(plan.Stake), Edge = CityMap.SingleCell };
                site.Draft.Write(at, cell with { Terrain = cell.Terrain | Terrain.OpenSite }, remember: true);
            }
        }

        /// <summary>The obelisk is there from the start, and stakes mark where the walls and the temple before the gate will be.</summary>
        private static void PlaceSunTemple(Construction site, (int X, int Y) handle)
        {
            foreach (var (kind, x, y, size) in SunTemple.Parts)
            {
                var (west, north) = (handle.X + x, handle.Y + y);
                if (kind == TemplePart.Obelisk)
                {
                    site.Draft.PutSquare((west, north), size, SunTemple.Rough, Terrain.Building);
                    continue;
                }
                foreach (var at in site.Rectangle((west, north), (west + size - 1, north + size - 1)))
                {
                    bool isStaked = kind is TemplePart.Vestibule or TemplePart.Foretemple or (>= TemplePart.NorthCorner and <= TemplePart.WestCorner)
                        && (at.X == west || at.X == west + size - 1) && (at.Y == north || at.Y == north + size - 1);
                    MarkPart(site, at, isStaked);
                }
            }
        }

        /// <summary>The floors of the four pieces are there from the start, and stakes mark the corners of the yard.</summary>
        private static void PlaceMausoleum(Construction site, (int X, int Y) north)
        {
            for (int i = 0; i < Mausoleum.Parts.Count; i++)
            {
                var part = Mausoleum.Parts[i];
                var at   = (X: north.X + part.X, Y: north.Y + part.Y);
                if (i < Mausoleum.Pieces) site.Draft.PutSquare(at, part.Size, Mausoleum.OnSite(i), Terrain.Building);
                else MarkPart(site, at, part.IsStaked);
            }
        }

        // A cell that the works have not come to yet.
        private static void MarkPart(Construction site, (int X, int Y) at, bool isStaked)
        {
            site.Draft.Split(at);
            site.Draft.Place(at, Terrain.Building | Terrain.OpenSite, isStaked ? MonumentPlan.StakeIn(site.Map.Monument) : site.Map.ImageAt(at.X, at.Y)!.Value);
        }
    }
}
