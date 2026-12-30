using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The buildings that look better, and work better, where it is pleasant.</summary>
    internal class Surroundings(CityScene scene)
    {
        private const int Pleasant = 30;

        /// <summary>The bazaar has room for a second trader.</summary>
        public static bool IsFineBazaar(CityScene scene, Building bazaar) => scene.Pleasantness[bazaar.X, bazaar.Y] > Pleasant;

        /// <summary>Few people want to carry water where it is not pleasant.</summary>
        public static bool IsFineSupply(CityScene scene, Building supply) => scene.Pleasantness[supply.X, supply.Y] >= Pleasant;

        /// <summary>Draws the building the way it looks in its place.</summary>
        public void Dress(Building building)
        {
            bool? isFine = building.Type switch
            {
                BuildingCatalog.Bazaar => IsFineBazaar(scene, building),
                BuildingCatalog.WaterSupply when building.Workers > 0 => IsFineSupply(scene, building),
                _ => null,
            };
            if (isFine is not { } fine) return;
            var image = fine ? BuildingCatalog.FineImageOf(building.Type)!.Value : BuildingCatalog.Find(building.Type)!.Image;
            if (scene.Map.ImageAt(building.X, building.Y) != image) scene.Show(building, image);
        }
    }
}
