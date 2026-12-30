using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>The monuments of Alexandria go on open ground, but for the lighthouse, which goes on rock with its door beside it.</summary>
    internal sealed class AlexandrianRule : PlacementRule
    {
        public override bool Handles(BuildingKind kind) => AlexandrianMonument.OfType(kind.Type) != null;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) =>
            AlexandrianMonument.OfType(tool.Kind!.Type) is { IsOnRock: true } lighthouse
                ? FreeWhere(site, tool, Construction.CellsOf(tool, x, y), (at, i) => IsDoorOf(lighthouse, i) ? Construction.HasNothing(site.Map.TerrainAt(at.X, at.Y)) : IsRock(site.Map, at))
                : AreFree(site, tool, x, y);

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            var monument = AlexandrianMonument.OfType(tool.Kind!.Type)!;
            if (!IsFree(site, tool, north))
                return monument.IsOnRock && !Construction.CellsOf(tool, north.X, north.Y).Where((_, i) => !IsDoorOf(monument, i)).All(at => IsRock(site.Map, at)) ? BuildResult.NotInCliff : BuildResult.Blocked;
            for (int i = 0; i < monument.Parts.Count; i++)
            {
                var part   = monument.Parts[i];
                var corner = (X: north.X + part.X, Y: north.Y + part.Y);
                if (monument.FirstStage == 0) site.Draft.PutSquare(corner, part.Size, monument.ImageAt(i, 0)!.Value, Terrain.Building);
                else
                    foreach (var at in site.Rectangle(corner, (corner.X + part.Size - 1, corner.Y + part.Size - 1))) // people may walk there
                        site.Draft.Place(at, Terrain.OpenSite, monument.HasStake(i, (at.X - corner.X, at.Y - corner.Y)) ? monument.StakeImage : site.Map.ImageAt(at.X, at.Y)!.Value);
            }
            if (!monument.OwnsDoor) return BuildResult.Done;
            var door = (X: north.X + monument.Door.X, Y: north.Y + monument.Door.Y);
            site.Draft.Split(door);
            var ground = site.Map.CellAt(door.X, door.Y);
            site.Draft.Write(door, ground with { Terrain = ground.Terrain | Terrain.Building | Terrain.OpenSite }, remember: true);
            return BuildResult.Done;
        }

        // The cells come part by part, and then the door.
        private static bool IsDoorOf(AlexandrianMonument monument, int cell) => monument.OwnsDoor && cell == monument.Parts.Sum(part => part.Size * part.Size);

        private static bool IsRock(CityMap map, (int X, int Y) at) => map.Contains(at.X, at.Y) && (map.TerrainAt(at.X, at.Y) & ~Ground.Free) == Terrain.Rock;
    }
}
