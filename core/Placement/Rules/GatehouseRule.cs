using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A gatehouse has two towers, and a passage between them that may go over a road.</summary>
    internal sealed class GatehouseRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Type == BuildingCatalog.Gatehouse;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            FreeWhere(site, tool, Construction.CellsOf(tool, x, y), (at, _) => Construction.HasNothing(site.InTheWay(tool, at.X, at.Y))
                || Gatehouse.IsPassage((at.X - x, at.Y - y), tool.IsTurned) && site.IsBareRoad(at));

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            foreach (var piece in Gatehouse.PiecesOf(tool.IsTurned, site.Patron))
                site.Draft.PutSquare((north.X + piece.X, north.Y + piece.Y), piece.Size, piece.Image, Terrain.Building | Terrain.Gate | (piece.IsPassage ? Terrain.Road : 0));
            return DoneFor(site, tool.Kind!);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            Gatehouse.PiecesOf(tool.IsTurned, site.Patron).Select(piece => (piece.X, piece.Y, piece.Image, piece.Size));
    }
}
