using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement.Rules;

namespace Pharaoh.Core.Placement
{
    /// <summary>
    /// Where some kinds of building go, and what they put on the map. A rule keeps nothing of its own: what is being built, and what is
    /// known of the city, is in the construction.
    /// </summary>
    internal abstract class PlacementRule
    {
        /// <summary>All of them. The first that handles a kind is the one that counts.</summary>
        public static IReadOnlyList<PlacementRule> All { get; } =
        [
            new UpgradeRule(), new BridgeRule(), new ShoreRule(), new LiftRule(), new CrossingRule(), new RoadRule(), new ThickWallRule(), new GatehouseRule(),
            new AlexandrianRule(), new AbuSimbelRule(), new TombRule(), new MonumentRule(), new GroundworksRule(), new PlainGroundRule(),
        ];

        // Asked once for each kind, since the mouse asks all the time.
        private static readonly Dictionary<int, PlacementRule> ByType = BuildingCatalog.All.ToDictionary(kind => kind.Type, kind => All.First(rule => rule.Handles(kind)));

        /// <summary>Plots, roads and clearing have no kind, and go by the cells of plain ground.</summary>
        public static PlacementRule For(BuildingKind? kind) => ByType.GetValueOrDefault(kind?.Type ?? 0) ?? All[^1];

        public abstract bool Handles(BuildingKind kind);

        /// <summary>All the cells that it takes there.</summary>
        public virtual IEnumerable<(int X, int Y)> SiteOf(Construction site, BuildTool tool, int x, int y) => Construction.CellsOf(tool, x, y);

        /// <summary>Which cells of the site are fine for the building. Those where it is already being shown are, but most kinds still mind who walks in.</summary>
        public abstract bool[] FreeCells(Construction site, BuildTool tool, int x, int y);

        /// <summary>What prevents it besides its cells, or null.</summary>
        public virtual BuildResult? WhyNot(Construction site, BuildTool tool, int x, int y) => null;

        /// <summary>Puts it on the draft and sets its price.</summary>
        /// <returns>Done, or why it cannot be there.</returns>
        public abstract BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north);

        /// <summary>The same after the mouse went from one place to another. Most kinds only mind where it is now.</summary>
        public virtual BuildResult Drag(Construction site, BuildTool tool, (int X, int Y) from, (int X, int Y) to) => Place(site, tool, to);

        /// <summary>What it would put on the map, from the cell under the mouse. See <see cref="Construction.GhostOf"/>.</summary>
        public virtual IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) => [(0, 0, tool.Kind!.Image, tool.Kind.Size)];

        protected bool IsFree(Construction site, BuildTool tool, (int X, int Y) north) => FreeCells(site, tool, north.X, north.Y).All(isFree => isFree);

        /// <summary>Which cells have nothing in the way of the building.</summary>
        protected static bool[] AreFree(Construction site, BuildTool tool, int x, int y) => Construction.CellsOf(tool, x, y).Select(at => site.IsFree(tool, at.X, at.Y)).ToArray();

        /// <summary>Which cells suit the building and have nobody in them. Those where it is already being shown do.</summary>
        /// <param name="suits">Asked with the place of the cell among the others too.</param>
        protected static bool[] FreeWhere(Construction site, BuildTool tool, IEnumerable<(int X, int Y)> cells, Func<(int X, int Y), int, bool> suits) =>
            cells.Select((at, i) => site.IsShown(tool, at) || site.Map.Contains(at.X, at.Y) && !site.Rules.IsOccupied(at.X, at.Y) && suits(at, i)).ToArray();

        /// <summary>It was put there, for the price of its kind.</summary>
        protected static BuildResult DoneFor(Construction site, BuildingKind kind)
        {
            site.Cost = site.Models[kind.Type].Cost;
            return BuildResult.Done;
        }
    }
}
