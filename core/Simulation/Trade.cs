using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What caravans and ships have in common: when a city sends one, what it may take and bring, and who pays.</summary>
    internal class Trade(CityScene scene, Storage storage)
    {
        private const int DeepestDebt = -4999;
        private const int SmallQuota = 15, MediumQuota = 25;

        // How much the overseer keeps of what the people use, in loads, for cities with fewer people than that.
        private static readonly (int People, int Food, int Goods, int Papyrus, int Luxuries)[] Kept =
            [(1000, 6, 4, 3, 2), (2500, 12, 8, 6, 4), (5000, 24, 16, 12, 8), (int.MaxValue, 40, 30, 20, 15)];
        private const int KeptPerWorkshop = 2, KeptToBuild = 5, KeptOfOthers = 10;
        private const int Bricks = 12, Linen = 17, Luxuries = 19, Papyrus = 23;
        private const int BlessedPrice = 150; // percentage

        private readonly SavedCity _city = scene.City;
        private readonly Commerce _commerce = scene.City.Commerce;

        /// <summary>A day passes for the routes, by land and by sea.</summary>
        public void CountRoutes()
        {
            foreach (bool isBySea in new[] { true, false })
            {
                _city.SetOpenRoutes(isBySea, _commerce.Partners.Count(city => city.IsOpen && city.IsBySea == isBySea));
                _city.SetTradeDelay(isBySea, Math.Max(0, _city.TradeDelay(isBySea) - 1));
            }
        }

        /// <summary>
        /// The city that sends traders today, and the place for them among those it already sent. At most one does, and none
        /// while Ra or a storm keeps them away. A city with everyone out waits until someone is back.
        /// </summary>
        public (TradeCity City, int Slot)? Sender(bool isBySea, int daysBetween)
        {
            bool isClosed = _city.Gods.MonthsOf(DivineEffect.NoTrade) > 0 || _city.TradeDelay(isBySea) > 0;
            foreach (var each in _commerce.Partners.Where(city => city.IsOpen && city.IsBySea == isBySea))
            {
                var city = each;
                int slot = Enumerable.Range(0, SizeOf(city)).FirstOrDefault(slot => city.Trader(slot) == 0, -1);
                if (slot < 0) continue;
                if (city.Delay > 0)
                {
                    city.Delay--;
                    continue;
                }
                city.Delay = daysBetween;
                if (!isClosed) return (city, slot);
            }
            return null;
        }

        /// <summary>How many a city sends: from 1 to 3, by the average of its quotas.</summary>
        private int SizeOf(TradeCity city)
        {
            var quotas = Enumerable.Range(1, Commerce.Resources - 1).Where(r => city.Buys(r) || city.Sells(r))
                .Select(r => _commerce.QuotaOf(city, r)).Where(quota => quota > 0).ToArray();
            if (quotas.Length == 0) return 0;
            int size = quotas.Sum(quota => quota > MediumQuota ? 3 : quota > SmallQuota ? 2 : 1);
            return Math.Min(TradeCity.Slots, (size + quotas.Length - 1) / quotas.Length);
        }

        /// <summary>The city that a caravan or a ship comes from, or null.</summary>
        public TradeCity? HomeOf(Figure trader) =>
            _commerce.Cities.Where(city => city.Number == trader.TradeCity).FirstOrNull();

        /// <summary>Whoever came is gone, and another one may come.</summary>
        public void Dismiss(Figure trader) => _city.FigureStore.Delete(trader);

        public bool MayBuy(TradeCity city, int resource) => city.Buys(resource) && LoadsToBuy(city, resource) > 0;

        /// <summary>Loads of it that the city still wants and that there are over what is kept.</summary>
        public int LoadsToBuy(TradeCity city, int resource) =>
            _commerce.IsStockpiled(resource) || _commerce.OrderOf(resource) is not (TradeOrder.Export or TradeOrder.ExportSurplus) ? 0
                : Math.Max(0, Math.Min(_commerce.QuotaOf(city, resource) - _commerce.TradedWith(city, resource),
                    (storage.StockOf(resource) - LevelOf(resource) * Commerce.Load + Commerce.Load - 1) / Commerce.Load));

        public bool MaySell(TradeCity city, int resource) => city.Sells(resource) && _city.Funds >= DeepestDebt
            && _commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.ImportAsNeeded
            && _commerce.TradedWith(city, resource) < _commerce.QuotaOf(city, resource)
            && storage.StockOf(resource) < LevelOf(resource) * Commerce.Load;

        /// <summary>Whole loads of it that the city may still sell, without going over what is wanted.</summary>
        public int LoadsToSell(TradeCity city, int resource) => Math.Max(0, Math.Min(_commerce.QuotaOf(city, resource) - _commerce.TradedWith(city, resource),
            (LevelOf(resource) * Commerce.Load - storage.StockOf(resource)) / Commerce.Load));

        /// <summary>The city buys a load from the yard.</summary>
        public void Buy(Figure trader, TradeCity city, Building yard, int resource)
        {
            storage.Take(yard, resource, Commerce.Load);
            var (paid, received) = _commerce.PriceOf(resource);
            if (_city.Gods.MonthsOf(DivineEffect.DearExports) > 0) received = received * BlessedPrice / 100;
            _city.Funds += received;
            _city.Accounts.Add(Entry.Exports, received);
            _commerce.CountLoad(city, resource);
            _city.CountTraderLoad(trader.Trader, resource, isBought: true, paid);
        }

        /// <summary>The city sells a load, which goes to the yard.</summary>
        public void Sell(Figure trader, TradeCity city, Building yard, int resource)
        {
            storage.Add(yard, resource, Commerce.Load);
            var (paid, received) = _commerce.PriceOf(resource);
            _city.Funds -= paid;
            _city.Accounts.Add(Entry.Imports, paid);
            _commerce.CountLoad(city, resource);
            _city.CountTraderLoad(trader.Trader, resource, isBought: false, received);
        }

        /// <summary>Loads to keep, or to import up to: what the player set, or what the overseer finds enough.</summary>
        private int LevelOf(int resource) =>
            _commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.Export ? _commerce.LevelOf(resource) : EnoughOf(resource);

        /// <summary>Loads that the overseer finds enough for the city.</summary>
        public int EnoughOf(int resource)
        {
            var kept = Kept.First(row => _city.Population < row.People);
            return resource switch
            {
                <= Building.FoodKinds => kept.Food,
                Building.Pottery or Building.Beer or Linen => kept.Goods,
                Papyrus => kept.Papyrus,
                Luxuries => kept.Luxuries,
                Bricks => KeptToBuild,
                _ when _city.Buildings().Count(b => b.Workers > 0 && BuildingCatalog.Uses(b.Type, resource)) is > 0 and var shops
                    => (shops + 1) * KeptPerWorkshop,
                _ => BuildingCatalog.All.Any(kind => BuildingCatalog.Uses(kind.Type, resource)) ? KeptPerWorkshop : KeptOfOthers,
            };
        }
    }
}
