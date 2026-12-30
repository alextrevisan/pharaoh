using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>Gardens, plazas, walls and ditches change the ground from one place to another, and are paid for by the cell.</summary>
    internal sealed class GroundworksRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => BuildingCatalog.IsGround(kind.Type);

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            tool.Kind!.Type == BuildingCatalog.Plaza ? [site.IsPavedRoad((x, y)) || site.IsShown(tool, (x, y))] : AreFree(site, tool, x, y);

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north) => Drag(site, tool, north, north);

        public override BuildResult Drag(Construction site, BuildTool tool, (int X, int Y) from, (int X, int Y) to)
        {
            if (tool.Kind!.Type == BuildingCatalog.Ditch) PlaceDitches(site, tool, from, to);
            else if (tool.Kind.Type == BuildingCatalog.Plaza) PlacePlazas(site, tool.Kind, from, to);
            else Fill(site, tool, from, tool.Kind.Type == BuildingCatalog.Wall ? Walls.EndOf(from, to) : to);
            return !site.Draft.IsEmpty ? BuildResult.Done : tool.Kind.Type == BuildingCatalog.Plaza ? BuildResult.WrongSite : BuildResult.Blocked;
        }

        /// <summary>Gardens and walls take the free cells of a rectangle.</summary>
        private static void Fill(Construction site, BuildTool tool, (int X, int Y) from, (int X, int Y) to)
        {
            foreach (var at in site.Rectangle(from, to).Where(at => site.IsFree(tool, at.X, at.Y)).ToArray())
            {
                site.Draft.Place(at, tool.Kind!.Type == BuildingCatalog.Wall ? Walls.Ground : Terrain.Garden, tool.Kind.Image);
                site.Cost += site.Models[tool.Kind.Type].Cost;
            }
        }

        /// <summary>Plazas take the paved roads of a rectangle, and only change how they look.</summary>
        private static void PlacePlazas(Construction site, BuildingKind kind, (int X, int Y) from, (int X, int Y) to)
        {
            foreach (var at in site.Rectangle(from, to).Where(site.IsPavedRoad).ToArray())
            {
                site.Draft.SetImage(at, kind.Image);
                site.Cost += site.Models[kind.Type].Cost;
            }
        }

        /// <summary>Ditches go like roads, and across them.</summary>
        private static void PlaceDitches(Construction site, BuildTool tool, (int X, int Y) from, (int X, int Y) to)
        {
            foreach (var at in site.Route(from, to, Terrain.Road).Where(MayDig).ToArray())
            {
                if (site.IsPlainRoad(at)) site.Draft.Place(at, Terrain.Road | Terrain.Ditch, Ditches.Crossing(isFull: false, site.IsPavedRoad(at)));
                else site.Draft.Place(at, Terrain.Ditch, tool.Kind!.Image);
                site.Cost += site.Models[tool.Kind!.Type].Cost;
            }

            bool MayDig((int X, int Y) at) => !Ditches.Has(site.Map, at)
                && (site.HasRoad(at) ? site.IsPlainRoad(at) && !PlainEdge.Has(site.Map, at) : Construction.Accepts(tool, site.InTheWay(tool, at.X, at.Y)));
        }
    }
}
