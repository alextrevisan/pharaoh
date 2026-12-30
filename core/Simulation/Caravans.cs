using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The caravans of the cities with an open land route. They go from one storage yard to another, buying and
    /// selling a load at a time, and leave when there is nothing left to trade.
    /// </summary>
    internal class Caravans(CityScene scene, Walking walking, Storage storage, Trade trade)
    {
        public const int Leader = FigureType.CaravanLeader, Donkey = FigureType.Donkey;

        private const FigureAction Waiting = (FigureAction)8, Arriving = (FigureAction)9;
        public const FigureAction Trading = (FigureAction)10, Leaving = (FigureAction)11;
        private const int LeaderImage = 16500, DonkeyImage = 3971, Donkeys = 2;
        private const int DaysBetween = 4, StepsToChoose = 20, StepsPerLoad = 10;
        /// <summary>Loads each caravan may take, and as many that it may bring.</summary>
        private const int Capacity = 8;

        private readonly SavedCity _city = scene.City;

        /// <summary>A day passes.</summary>
        public void Update()
        {
            if (trade.Sender(isBySea: false, DaysBetween) is { } sender) Arrive(sender.City, sender.Slot);
        }

        private void Arrive(TradeCity city, int slot)
        {
            var entry = _city.Scenario.Entry;
            if (walking.Appear(Leader, entry, Waiting) is not { } leader) return;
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
        }

        public void Move(Figure leader)
        {
            if (trade.HomeOf(leader) is not { } city)
            {
                _city.FigureStore.Delete(leader);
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
                    bool isOpen = yard is { InUse: true, Type: BuildingCatalog.StorageYard } && storage.Lets(yard, StoreUsers.Caravans);
                    bool bought = isOpen && Buy(leader, city, yard);
                    bool sold   = isOpen && Sell(leader, city, yard);
                    if (!bought && !sold) GoOn(leader, city);
                    break;
                default:
                    if (walking.Walk(leader)) Walking.Animate(leader, LeaderImage);
                    else if (leader.Action == Arriving) (leader.Action, leader.Wait) = (Trading, 0);
                    else trade.Dismiss(leader);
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
            else trade.Dismiss(leader);
        }

        /// <summary>By the roads, if they get there.</summary>
        private bool HeadTo(Figure leader, (int X, int Y) to) => walking.Head(leader, to, onRoads: true) || walking.Head(leader, to);

        /// <summary>The closest yard with business, better if it has more of it.</summary>
        private Building? BestYard(Figure leader, TradeCity city)
        {
            const int perLoadToBuy = 4, perEmptySpace = 16, perSharedSpace = 8;
            Building? best = null;
            int shortest   = int.MaxValue;
            foreach (var yard in _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard && b.HasRoad && storage.Lets(b, StoreUsers.Caravans)))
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

        private IEnumerable<int> Wares(Figure leader, TradeCity city, Building yard) => _city.TraderLoads(leader.Trader).Sold >= Capacity ? []
            : Enumerable.Range(1, Commerce.Resources - 1)
                .Where(resource => trade.MaySell(city, resource) && _city.Accepts(yard, resource) && storage.RoomFor(yard, resource) > 0);

        private bool MayBuy(Figure leader, TradeCity city, int resource) =>
            _city.TraderLoads(leader.Trader).Bought < Capacity && trade.MayBuy(city, resource);

        private bool Buy(Figure leader, TradeCity city, Building yard)
        {
            int resource = storage.SpacesOf(yard).Where(space => space.Goods >= Commerce.Load && MayBuy(leader, city, space.Stored))
                .Select(space => space.Stored).FirstOrDefault();
            if (resource == 0) return false;
            trade.Buy(leader, city, yard, resource);
            return true;
        }

        private bool Sell(Figure leader, TradeCity city, Building yard)
        {
            // Goes around the resources, so that a caravan brings some of each.
            int last     = _city.LastImport;
            int resource = Wares(leader, city, yard).OrderBy(ware => ware <= last).ThenBy(ware => ware).FirstOrDefault();
            if (resource == 0) return false;
            trade.Sell(leader, city, yard, resource);
            _city.LastImport = resource;
            leader.Amount    = _city.TraderLoads(leader.Trader).Sold;
            return true;
        }

        /// <summary>Each donkey goes where the one ahead of it just was.</summary>
        public void Follow(Figure donkey)
        {
            var ahead = _city.Figure(donkey.Follows);
            if (!ahead.InUse || ahead.Type is not (Leader or Donkey))
            {
                _city.FigureStore.Delete(donkey);
                return;
            }
            if (walking.Trail(donkey, ahead.Previous)) Walking.Animate(donkey, DonkeyImage);
        }
    }
}
