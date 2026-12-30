using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A bridge goes from the shore under the mouse to the other. It costs by the cell, and leaves the water as it is.</summary>
    internal sealed class BridgeRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => kind.Site == Site.River;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) => [From(site, tool, x, y).Length > 0];

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            var bridge = Bridges.From(site.Map, north.X, north.Y);
            if (bridge.Length == 0) return BuildResult.WrongSite;
            foreach (var (x, y, piece) in bridge)
            {
                var water = site.Map.CellAt(x, y);
                site.Draft.Write((x, y), water with { Terrain = water.Terrain | Terrain.Road, Bridge = piece }, remember: true);
                site.Cost += site.Models[tool.Kind!.Type].Cost;
            }
            return BuildResult.Done;
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            From(site, tool, x, y) is { Length: > 0 } bridge ? bridge.Select(cell => (cell.X - x, cell.Y - y, Bridges.ImageOf(cell.Piece)!.Value, 1)).OrderBy(cell => cell.Item1 + cell.Item2)
                : base.GhostOf(site, tool, x, y);

        /// <summary>The bridge that the tool would build from there. What is being shown is already on the map.</summary>
        private static (int X, int Y, byte Piece)[] From(Construction site, BuildTool tool, int x, int y) =>
            site.IsShown(tool, (x, y)) ? site.Draft.Changed.Select(at => (at.X, at.Y, site.Map.BridgeAt(at.X, at.Y))).Where(cell => cell.Item3 != 0).ToArray() : Bridges.From(site.Map, x, y);
    }
}
