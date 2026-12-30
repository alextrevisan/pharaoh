using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Tells how to build another of something that the city has.</summary>
    internal static class Copying
    {
        /// <summary>Null if there is nothing in the cell that can be built again.</summary>
        public static BuildTool? ToolAt(CityScene scene, int x, int y)
        {
            if (!scene.Map.Contains(x, y)) return null;
            var terrain = scene.Map.TerrainAt(x, y);
            if (Venues.Find(scene.Map, x, y) is { } venue) return For(venue.Type);
            if ((terrain & Terrain.Building) != 0 && scene.City.BuildingAt(x, y) is > 0 and var id)
            {
                var building = scene.City.Building(id);
                if (building.IsHouse) return BuildTool.House;
                if (building.Type is Forts.Fort or Forts.Ground)
                    building = scene.City.Buildings().FirstOrDefault(b => b.Type == Forts.Fort && b.Company == building.Company);
                else building = Reports.WholeOf(scene, building, x, y);
                int type = building.Type == Forts.Fort ? building.Soldiers : building.Type;
                if (For(type) is not { } tool || tool.Kind!.IsMonument) return null;
                if (Statues.Has(type) && scene.Map.ImageAt(building.X, building.Y) is { } style) return BuildTool.For(tool.Kind with { Image = style });
                return scene.Map.IsMirrored(x, y) ? tool.Turned() : tool;
            }
            // A gatehouse and a ditch may have a road.
            if ((terrain & Terrain.Ditch) != 0) return For(BuildingCatalog.Ditch);
            if (Beautification.IsPlaza(scene.Map.ImageAt(x, y))) return For(BuildingCatalog.Plaza);
            if ((terrain & Terrain.Garden) != 0) return For(BuildingCatalog.Garden);
            if ((terrain & Terrain.Wall) != 0) return For(BuildingCatalog.Wall);
            return (terrain & Terrain.Road) != 0 ? BuildTool.Road : null;
        }

        private static BuildTool? For(int type) => BuildingCatalog.Find(type) is { } kind ? BuildTool.For(kind) : null;
    }
}
