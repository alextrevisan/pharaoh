using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A tower takes the place of a wall that is as thick as it.</summary>
    internal sealed class ThickWallRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Site == Site.ThickWall;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            FreeWhere(site, tool, Construction.CellsOf(tool, x, y), (at, _) => Walls.Has(site.Map, at.X, at.Y));

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!Construction.CellsOf(tool, north.X, north.Y).All(at => Walls.Has(site.Map, at.X, at.Y))) return BuildResult.WrongSite;
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            site.Draft.PutSquare(north, tool.Kind!.Size, tool.Kind.Image, Terrain.Building | Terrain.Gate);
            return DoneFor(site, tool.Kind);
        }
    }
}
