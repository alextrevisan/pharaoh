using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The caravans of the cities with an open land route. They go from one storage yard to another, buying and
    /// selling a load at a time, and leave when there is nothing left to trade.
    /// </summary>
    internal class Caravans(CityScene scene, Walking walking, Storage storage)
    {
        public const int Leader = 19, Donkey = 21;

        private const FigureAction Waiting = (FigureAction)8, Arriving = (FigureAction)9;
        public const FigureAction Trading = (FigureAction)10, Leaving = (FigureAction)11;
        private const int LeaderImage = 16500, DonkeyImage = 3971, Donkeys = 2;
        private const int DaysBetween = 4, StepsToChoose = 20, StepsPerLoad = 10;
        /// <summary>Loads each caravan may take, and as many that it may bring.</summary>
        private const int Capacity = 8;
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

        /// <summary>A day passes. At most one caravan arrives, and none while Ra or a storm keeps them away.</summary>
        public void Update()
        {
            foreach (bool isBySea in new[] { true, false })
            {
                _city.SetOpenRoutes(isBySea, _commerce.Partners.Count(city => city.IsOpen && city.IsBySea == isBySea));
                _city.SetTradeDelay(isBySea, Math.Max(0, _city.TradeDelay(isBySea) - 1));
            }
            bool isClosed = _city.MonthsOf(DivineEffect.NoTrade) > 0 || _city.TradeDelay(isBySea: false) > 0;
            foreach (var each in _commerce.Partners.Where(city => city is { IsOpen: true, IsBySea: false }))
            {
                var city = each;
                if (city.Delay > 0)
                {
                    city.Delay--;
                    continue;
                }
                city.Delay = DaysBetween;
                if (isClosed) continue;
                int slot = Enumerable.Range(0, SizeOf(city)).FirstOrDefault(slot => city.Trader(slot) == 0, -1);
                if (slot >= 0 && Arrive(city, slot)) return;
            }
        }

        /// <summary>How many caravans a city sends: from 1 to 3, by the average of its quotas.</summary>
        private int SizeOf(TradeCity city)
        {
            var quotas = Enumerable.Range(1, Commerce.Resources - 1).Where(r => city.Buys(r) || city.Sells(r))
                .Select(r => _commerce.QuotaOf(city, r)).Where(quota => quota > 0).ToArray();
            if (quotas.Length == 0) return 0;
            int size = quotas.Sum(quota => quota > MediumQuota ? 3 : quota > SmallQuota ? 2 : 1);
            return Math.Min(TradeCity.Slots, (size + quotas.Length - 1) / quotas.Length);
        }

        private bool Arrive(TradeCity city, int slot)
        {
            var entry = _city.Scenario.Entry;
            if (walking.Appear(Leader, entry, Waiting) is not { } leader) return false;
            leader.TradeCity = (byte)city.Number;
            leader.Trader    = (byte)_city.NewTrader();
            Walking.Animate(leader, LeaderImage);
            city.SetTrader(slot, leader.Id);

            int ahead = leader.Id;
            for (int i = 0; i < Donkeys && walking.Appear(Donkey, entry, Waiting) is { } donkey; i++)
            {
                donkey.Follows = ahead;
                Walking.Animate(donkey, DonkeyImage);
                ahead = donkey.Id;
            }
            return true;
        }

        public void Move(Figure leader)
        {
            if (_commerce.Cities.Where(city => city.Number == leader.TradeCity).Select(city => (TradeCity?)city).FirstOrDefault() is not { } city)
            {
                _city.DeleteFigure(leader);
                return;
            }
            switch (leader.Action)
            {
                case Waiting:
                    if (++leader.Wait > StepsToChoose) GoOn(leader, city);
                    break;
                case Trading:
                    if (++leader.Wait <= StepsPerLoad) return;
                    leader.Wait = 0;
                    var yard = _city.Building(leader.Target);
                    bool bought = yard is { InUse: true, Type: BuildingCatalog.StorageYard } && Buy(leader, city, yard);
                    bool sold   = yard is { InUse: true, Type: BuildingCatalog.StorageYard } && Sell(leader, city, yard);
                    if (!bought && !sold) GoOn(leader, city);
                    break;
                default:
                    if (walking.Walk(leader)) Walking.Animate(leader, LeaderImage);
                    else if (leader.Action == Arriving) (leader.Action, leader.Wait) = (Trading, 0);
                    else Depart(leader, city);
                    break;
            }
        }

        private void GoOn(Figure leader, TradeCity city)
        {
            leader.Wait = 0;
            if (BestYard(leader, city) is { } yard && HeadTo(leader, yard.Road))
            {
                leader.Target = yard.Id;
                leader.Action = Arriving;
            }
            else if (HeadTo(leader, _city.Scenario.Exit)) leader.Action = Leaving;
            else Depart(leader, city);
        }

        /// <summary>By the roads, if they get there.</summary>
        private bool HeadTo(Figure leader, (int X, int Y) to) => walking.Head(leader, to, onRoads: true) || walking.Head(leader, to);

        private void Depart(Figure leader, TradeCity city)
        {
            for (int slot = 0; slot < TradeCity.Slots; slot++)
                if (city.Trader(slot) == leader.Id) city.SetTrader(slot, 0);
            _city.DeleteFigure(leader);
        }

        /// <summary>The closest yard with business, better if it has more of it.</summary>
        private Building? BestYard(Figure leader, TradeCity city)
        {
            const int perLoadToBuy = 4, perEmptySpace = 16, perSharedSpace = 8;
            Building? best = null;
            int shortest   = int.MaxValue;
            foreach (var yard in _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard && b.HasRoad))
            {
                if (leader.Action == Trading && yard.Id == leader.Target) continue;
                var toSell = Wares(leader, city, yard).ToArray();
                int worth  = 0;
                foreach (var space in storage.SpacesOf(yard))
                {
                    if (space.Goods >= Commerce.Load && MayBuy(leader, city, space.Stored)) worth += perLoadToBuy;
                    if (toSell.Length > 0 && space.Goods == 0) worth += perEmptySpace;
                    else if (toSell.Contains(space.Stored) && space.Goods < Storage.Capacity) worth += perSharedSpace;
                }
                if (worth == 0) continue;
                int distance = Math.Max(Math.Abs(yard.X - leader.At.X), Math.Abs(yard.Y - leader.At.Y)) - worth;
                if (distance < shortest) (best, shortest) = (yard, distance);
            }
            return best;
        }

        private IEnumerable<int> Wares(Figure leader, TradeCity city, Building yard) => Enumerable.Range(1, Commerce.Resources - 1)
            .Where(resource => MaySell(leader, city, resource) && _city.Accepts(yard, resource) && storage.RoomFor(yard, resource) > 0);

        private bool MayBuy(Figure leader, TradeCity city, int resource) =>
            _city.TraderLoads(leader.Trader).Bought < Capacity && city.Buys(resource) && !_commerce.IsStockpiled(resource)
            && _commerce.OrderOf(resource) is TradeOrder.Export or TradeOrder.ExportSurplus
            && _commerce.TradedWith(city, resource) < _commerce.QuotaOf(city, resource)
            && storage.StockOf(resource) > LevelOf(resource) * Commerce.Load;

        private bool MaySell(Figure leader, TradeCity city, int resource) =>
            _city.TraderLoads(leader.Trader).Sold < Capacity && city.Sells(resource) && _city.Funds >= DeepestDebt
            && _commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.ImportAsNeeded
            && _commerce.TradedWith(city, resource) < _commerce.QuotaOf(city, resource)
            && storage.StockOf(resource) < LevelOf(resource) * Commerce.Load;

        private bool Buy(Figure leader, TradeCity city, Building yard)
        {
            int resource = storage.SpacesOf(yard).Where(space => space.Goods >= Commerce.Load && MayBuy(leader, city, space.Stored))
                .Select(space => space.Stored).FirstOrDefault();
            if (resource == 0) return false;
            storage.Take(yard, resource, Commerce.Load);
            var (paid, received) = _commerce.PriceOf(resource);
            if (_city.MonthsOf(DivineEffect.DearExports) > 0) received = received * BlessedPrice / 100;
            _city.Funds += received;
            _city.Accounts.Add(Entry.Exports, received);
            _commerce.CountLoad(city, resource);
            _city.CountTraderLoad(leader.Trader, resource, isBought: true, paid);
            return true;
        }

        private bool Sell(Figure leader, TradeCity city, Building yard)
        {
            // Goes around the resources, so that a caravan brings some of each.
            int last     = _city.LastImport;
            int resource = Wares(leader, city, yard).OrderBy(ware => ware <= last).ThenBy(ware => ware).FirstOrDefault();
            if (resource == 0) return false;
            storage.Add(yard, resource, Commerce.Load);
            var (paid, received) = _commerce.PriceOf(resource);
            _city.Funds -= paid;
            _city.Accounts.Add(Entry.Imports, paid);
            _city.LastImport = resource;
            _commerce.CountLoad(city, resource);
            _city.CountTraderLoad(leader.Trader, resource, isBought: false, received);
            leader.Amount = _city.TraderLoads(leader.Trader).Sold;
            return true;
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
                _ when _city.Buildings().Count(b => b.Workers > 0 && BuildingCatalog.MaterialOf(b.Type) == resource) is > 0 and var shops
                    => (shops + 1) * KeptPerWorkshop,
                _ => BuildingCatalog.All.Any(kind => BuildingCatalog.MaterialOf(kind.Type) == resource) ? KeptPerWorkshop : KeptOfOthers,
            };
        }

        /// <summary>Each donkey goes where the one ahead of it just was.</summary>
        public void Follow(Figure donkey)
        {
            var ahead = _city.Figure(donkey.Follows);
            if (!ahead.InUse || ahead.Type is not (Leader or Donkey))
            {
                _city.DeleteFigure(donkey);
                return;
            }
            if (walking.Trail(donkey, ahead.Previous)) Walking.Animate(donkey, DonkeyImage);
        }
    }
}
