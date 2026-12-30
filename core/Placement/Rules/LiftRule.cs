using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A water lift goes on the bank of a river or of the floodplain.</summary>
    internal sealed class LiftRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Site == Site.Bank;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            ShoreRule.FreeCells(site, tool, Construction.CellsOf(tool, x, y).ToArray(), Lifts.SideAt(site.Map, x, y) != null);

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (Lifts.SideAt(site.Map, north.X, north.Y) is not { } side) return BuildResult.WrongSite;
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            ShoreRule.Put(site, Construction.CellsOf(tool, north.X, north.Y).ToArray(), Lifts.ImageOf(side, Lifts.IsByPlain(site.Map, north.X, north.Y)), tool.Kind!.Size);
            return DoneFor(site, tool.Kind);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y)
        {
            int side = site.Map.Contains(x, y) ? Lifts.Find(site.Map.ImageAt(x, y)) ?? Lifts.SideAt(site.Map, x, y) ?? 0 : 0;
            return [(0, 0, Lifts.ImageOf(side, Lifts.IsByPlain(site.Map, x, y)), tool.Kind!.Size)];
        }
    }
}
