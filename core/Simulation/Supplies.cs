using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the player hears when they place a building that has nowhere to get its supplies from, as lines of the section of warnings.</summary>
    internal static class Supplies
    {
        private const int NeedsMeat = 235, BuildLodge = 236, BuildLodgeOrOrder = 237, BuildLodgeOrImport = 238;
        private const int NeedsStraw = 80, BuildGrainFarm = 81, OpenRouteForStraw = 146, OrderStraw = 147;

        public static IReadOnlyList<int> WarningsFor(SavedCity city, Storage storage, int type) => type switch
        {
            BuildingCatalog.Zoo => [.. OfMeat(city, storage), .. OfStraw(city, storage)],
            _ => [],
        };

        private static IEnumerable<int> OfMeat(SavedCity city, Storage storage)
        {
            const int meat = BuildingCatalog.GameMeat;
            if (storage.StockOf(meat) > 0) yield break;
            yield return NeedsMeat;
            if (Has(city, BuildingCatalog.HuntingLodge)) yield break;
            if (!city.Commerce.CanBuy(meat)) yield return BuildLodge;
            else if (!city.Commerce.CanBuy(meat, isOpen: true)) yield return BuildLodgeOrImport;
            else if (!IsOrdered(city, meat)) yield return BuildLodgeOrOrder;
        }

        private static IEnumerable<int> OfStraw(SavedCity city, Storage storage)
        {
            const int straw = BuildingCatalog.Straw;
            if (Has(city, BuildingCatalog.GrainFarm) || storage.StockOf(straw) > 0) yield break;
            yield return NeedsStraw;
            if (city.Permissions.WillAllow(BuildingCatalog.GrainFarm)) yield return BuildGrainFarm;
            else if (!city.Commerce.CanBuy(straw, isOpen: true)) yield return OpenRouteForStraw;
            else if (!IsOrdered(city, straw)) yield return OrderStraw;
        }

        private static bool Has(SavedCity city, int type) => city.Buildings().Any(b => b.Type == type);
        private static bool IsOrdered(SavedCity city, int resource) => city.Commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.ImportAsNeeded;
    }
}
