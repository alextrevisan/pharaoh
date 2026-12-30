using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>An altar or an oracle changes one of the halls of the temple complex, wherever in it the mouse is.</summary>
    internal sealed class UpgradeRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => TempleComplex.IsUpgrade(kind.Type);

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) => [site.IsShown(tool) || UpgradeAt(site.Map, tool.Kind!.Type, x, y) != null];

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (UpgradeAt(site.Map, tool.Kind!.Type, north.X, north.Y) is not { } upgrade)
                return site.Rules.HasBuilding(BuildingCatalog.FirstComplex) == false ? BuildResult.NoComplex
                    : TempleComplex.Find(site.Map, north.X, north.Y) == null ? BuildResult.NotOnComplex : BuildResult.HasUpgrade;
            foreach (var at in site.Rectangle((upgrade.X, upgrade.Y), (upgrade.X + TempleComplex.HallSize - 1, upgrade.Y + TempleComplex.HallSize - 1))) site.Draft.SetImage(at, upgrade.Image);
            return DoneFor(site, tool.Kind);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y) =>
            UpgradeAt(site.Map, tool.Kind!.Type, x, y) is { } upgrade ? [(upgrade.X - x, upgrade.Y - y, upgrade.Image, TempleComplex.HallSize)] : base.GhostOf(site, tool, x, y);

        /// <summary>Where the upgrade would go in the complex under the mouse, and its look. Null if there is no place for it.</summary>
        private static (int X, int Y, GameImage Image)? UpgradeAt(CityMap map, int type, int x, int y)
        {
            if (TempleComplex.Find(map, x, y) is not { } complex) return null;
            int upgrades = TempleComplex.UpgradesOf(map, complex), flag = TempleComplex.FlagOf(type), hall = TempleComplex.HallFor(type);
            if ((upgrades & flag) != 0) return null;
            var at = TempleComplex.HallAt(hall, complex.IsStanding);
            return (complex.X + at.X, complex.Y + at.Y, TempleComplex.HallOf(complex.God, hall, complex.IsStanding, flag));
        }
    }
}
