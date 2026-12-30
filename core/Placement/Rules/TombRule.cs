using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>A royal tomb goes in a cliff, and its entrance beside it, where people can come to it.</summary>
    internal sealed class TombRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => RoyalTomb.OfType(kind.Type) != null;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y)
        {
            var cells   = Construction.CellsOf(tool, x, y).ToArray();
            var door    = DoorOf(RoyalTomb.OfType(tool.Kind!.Type)!, x, y);
            bool isOpen = Cells.Sides.Select(side => (X: door.X + side.X, Y: door.Y + side.Y)).Any(at => site.Map.Contains(at.X, at.Y)
                && !cells.Contains(at) && (site.Map.TerrainAt(at.X, at.Y) & ~(Ground.Kept | Terrain.Road)) == 0);
            return FreeWhere(site, tool, cells, (at, _) => at == door ? isOpen && Construction.HasNothing(site.Map.TerrainAt(at.X, at.Y)) : Cliffs.Has(site.Map, at.X, at.Y));
        }

        /// <summary>All of it looks like bare ground at first, but the room by the entrance, which has no light yet.</summary>
        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            var tomb = RoyalTomb.OfType(tool.Kind!.Type)!;
            if (!IsFree(site, tool, north))
            {
                var door = DoorOf(tomb, north.X, north.Y);
                return Construction.CellsOf(tool, north.X, north.Y).All(at => at == door || Cliffs.Has(site.Map, at.X, at.Y)) ? BuildResult.NoWayIn : BuildResult.NotInCliff;
            }
            for (int i = 0; i < tomb.Parts.Count; i++)
            {
                var part   = tomb.Parts[i];
                var corner = (X: north.X + part.X, Y: north.Y + part.Y);
                if (i == 0) site.Draft.PutSquare(corner, part.Size, tomb.ImageOf(0, RoomStage.Digging, isDark: true, isFinished: false, 0), Terrain.Building);
                else
                    foreach (var at in site.Rectangle(corner, (corner.X + part.Size - 1, corner.Y + part.Size - 1)))
                        site.Draft.Place(at, Terrain.Building, tomb.ImageOf(i, RoomStage.Closed, isDark: true, isFinished: false, site.Map.RandomAt(at.X, at.Y)));
            }
            return BuildResult.Done;
        }

        private static (int X, int Y) DoorOf(RoyalTomb tomb, int x, int y)
        {
            var entrance = tomb.Parts.First(part => part.Kind == TombPart.Entrance);
            return (x + entrance.X, y + entrance.Y);
        }
    }
}
