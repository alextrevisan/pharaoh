using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A roadblock goes over a road, which stays under it.</summary>
    internal sealed class RoadRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Site == Site.Road;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            [site.IsRoadOrPreview((x, y)) && (site.Map.TerrainAt(x, y) & Terrain.Floodplain) == 0 /* the flood would take it */ && !site.Rules.IsOccupied(x, y)];

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!site.IsPlainRoad(north)) return BuildResult.WrongSite;
            // Someone in the way is not the fault of the place.
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            site.Draft.Place(north, Terrain.Building | Terrain.Road | site.Map.TerrainAt(north.X, north.Y) & Terrain.Ditch, tool.Kind!.Image);
            return DoneFor(site, tool.Kind);
        }
    }
}
