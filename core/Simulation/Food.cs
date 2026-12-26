using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The way of the food: delivery men take it from where it is made to a granary, buyers from there to a bazaar, and
    /// traders from the bazaar to the houses, which eat it every month. The other goods go the same way from the storage
    /// yards.
    /// </summary>
    internal class Food(CityScene scene, Walking walking, Storage storage)
    {
        public const int Trader = 26, Buyer = 39, Boy = 66;

        private const FigureAction Delivering = (FigureAction)10, BackFromDelivery = (FigureAction)15;
        private const FigureAction ToStore = (FigureAction)8, ToBazaar = (FigureAction)9;
        private const int TraderImage = 1776, BuyerImage = 1672, BoyImage = 1355;
        private const int Load = Carts.Load, NoItem = -1;
        // What a buyer goes for in a trip, how many loads of each it takes from a store, and in how many stores.
        private const int MostItems = 4, MostFoodLoads = 8, MostGoodsLoads = 4, MostStores = 3, FarthestStore = 40;
        // What a bazaar has when it goes for more, and what it wants to have. The food there is less of comes first.
        private const int LowFood = 50, EnoughFood = 600, MostGrain = 800, EnoughGoods = 100, MostGoods = 400, TimesAsked = 10, DaysBetweenBuyers = 8;
        private const int Reach = 2;
        internal const int TraderLength = 384;
        private const int Grain = 1, Fish = 7;
        private const int StockPerPerson = 6, BoughtPerPerson = 2, MostKinds = 4, MonthsOfGoods = 2, PlotsOfLarge = 4;

        /// <summary>What houses need besides food, and how much of it a level asks for.</summary>
        private static readonly (int Resource, Func<HouseModel, int> Needed)[] Goods =
            [(Building.Beer, level => level.Beer), (Building.Pottery, level => level.Pottery),
             (Building.Linen, level => level.Linen), (Building.Luxuries, level => level.Luxuries)];

        private readonly SavedCity _city = scene.City;

        /// <summary>Food in the granary that received the last delivery.</summary>
        public event Action<int>? Stored;

        public void Send(Building building)
        {
            if (building.Goods >= Load && BuildingCatalog.ResourceOf(building.Type) is >= 1 and <= Building.FoodKinds && BuildingCatalog.MaterialOf(building.Type) == null && building.Walker == 0) SendDelivery(building);
            if (building.Type == BuildingCatalog.Bazaar && building.Workers > 0) SendFrom(building);
        }

        private void SendDelivery(Building building)
        {
            int load    = building.Type is BuildingCatalog.HuntingLodge or BuildingCatalog.FishingWharf && TempleComplexes.GivesGame(_city) ? 2 * Load : Load;
            var granary = ClosestGranary(building, granary => storage.CanReceive(granary, BuildingCatalog.ResourceOf(building.Type)) && storage.RoomFor(granary, BuildingCatalog.ResourceOf(building.Type)) >= load);
            if (granary is not { } to || Start(Carts.Man, building, to.Road, Delivering, Carts.ManImage) is not { } man) return;
            if (building.Type is BuildingCatalog.HuntingLodge or BuildingCatalog.FishingWharf) _city.CountFoodSent(building.Type, load);
            building.Goods -= Load;
            building.Walker = man.Id;
            man.Target      = to.Id;
            man.Resource    = (byte)BuildingCatalog.ResourceOf(building.Type);
            man.Amount      = load;
        }

        /// <summary>The nearest one by road that fits, or null.</summary>
        private Building? ClosestGranary(Building from, Func<Building, bool> fits) =>
            scene.Nearest(from.Road, _city.Buildings().Where(b => b.Type == BuildingCatalog.Granary && fits(b)));

        private Figure? Start(int type, Building from, (int X, int Y) to, FigureAction action, int image)
        {
            if (walking.Appear(type, from.Road, action) is not { } figure) return null;
            figure.Building = from.Id;
            figure.Image    = image;
            if (walking.Head(figure, to, onRoads: true)) return figure;
            _city.DeleteFigure(figure);
            return null;
        }

        public void MoveDeliveryMan(Figure man)
        {
            var home = _city.Building(man.Building);
            if (!home.InUse || home.Walker != man.Id || man.Action != Delivering && man.Action != BackFromDelivery)
            {
                if (!home.InUse) _city.DeleteFigure(man);
                return;
            }
            if (walking.Walk(man))
            {
                Walking.Animate(man, Carts.ManImage);
                Carts.Show(man);
                return;
            }
            if (man.Action == Delivering)
            {
                Unload(man);
                if (walking.Head(man, home.Road, onRoads: true))
                {
                    man.Action = BackFromDelivery;
                    return;
                }
            }
            home.Walker = 0;
            // What did not fit anywhere goes back.
            home.Goods += man.Amount;
            _city.DeleteFigure(man);
        }

        private void Unload(Figure man)
        {
            var granary = _city.Building(man.Target);
            if (granary is not { InUse: true, Type: BuildingCatalog.Granary } || storage.RoomFor(granary, man.Resource) < man.Amount) return;
            storage.Add(granary, man.Resource, man.Amount);
            man.Resource = 0;
            man.Amount   = 0;
            Stored?.Invoke(GranaryCapacity - granary.GranarySpace);
        }

        public const int GranaryCapacity = 3200;

        private void SendFrom(Building bazaar)
        {
            if (Pace.Bazaar.DaysFor(bazaar.Workers * 100 / scene.Models[bazaar.Type].Employees) is not { } days) return;
            bool hasStock = Enumerable.Range(1, Building.FoodKinds).Concat(Goods.Select(good => good.Resource)).Any(resource => bazaar.BazaarStock(resource) > 0);
            if (bazaar.Walker == 0 && hasStock)
            {
                if (++bazaar.DaysSinceWalker <= days) return;
                bazaar.DaysSinceWalker = 0;
                bazaar.Walker = SendTrader(bazaar);
            }
            // The buyers of each bazaar, by its place in the list, have their days to leave. The first one takes turns with the recruiter.
            int place = _city.Buildings().Count(b => b.Type == BuildingCatalog.Bazaar && b.Id <= bazaar.Id);
            if (_city.CurrentDay % DaysBetweenBuyers == place % DaysBetweenBuyers)
            {
                if (bazaar.Recruiter == 0) bazaar.Recruiter = SendBuyer(bazaar, isForFood: true);
                if (bazaar.OtherBuyer == 0) bazaar.OtherBuyer = SendBuyer(bazaar, isForFood: false);
            }
            if (bazaar.OtherTrader == 0 && hasStock && Surroundings.IsFineBazaar(scene, bazaar)) bazaar.OtherTrader = SendTrader(bazaar);
        }

        /// <summary>The number of the trader that leaves, or zero.</summary>
        private int SendTrader(Building bazaar)
        {
            if (walking.Appear(Trader, bazaar.Road, FigureAction.Roaming) is not { } trader) return 0;
            trader.Image = TraderImage;
            walking.StartRoaming(trader, bazaar, TraderLength);
            return trader.Id;
        }

        /// <summary>The number of the buyer that leaves, or zero. One goes for food, and the other for goods.</summary>
        private int SendBuyer(Building bazaar, bool isForFood)
        {
            var sources = SourcesOf(bazaar, bazaar, isForFood);
            int enough  = isForFood ? EnoughFood : EnoughGoods;
            // First everything that is missing, and then what there is little of.
            var items = sources.Keys.Where(r => bazaar.BazaarStock(r) == 0).Concat(sources.Keys.Where(r => bazaar.BazaarStock(r) > 0 && bazaar.BazaarStock(r) < enough)).Take(MostItems).ToArray();
            if (items.Length == 0) return 0;
            int first = items.MinBy(bazaar.BazaarStock);
            if (isForFood && bazaar.BazaarStock(first) >= LowFood) first = items[^1];
            if (Start(Buyer, bazaar, sources[first].Road, ToStore, BuyerImage) is not { } buyer) return 0;
            buyer.Target = sources[first].Id;
            for (int i = 0; i < MostItems; i++) buyer.SetWanted(i, i < items.Length ? Building.SlotOf(items[i]) : NoItem);
            return buyer.Id;
        }

        /// <summary>The closest store to a building that has each of the things the bazaar takes.</summary>
        private Dictionary<int, Building> SourcesOf(Building bazaar, Building from, bool areFoods)
        {
            var found = new Dictionary<int, Building>();
            foreach (int resource in areFoods ? Enumerable.Range(1, Building.FoodKinds) : Goods.Select(good => good.Resource))
            {
                if (!areFoods)
                {
                    // Someone asked for it not long ago.
                    if (bazaar.Demand(resource) <= 0) continue;
                    bazaar.SetDemand(resource, bazaar.Demand(resource) - 1);
                }
                if (!_city.Accepts(bazaar, resource) || _city.Commerce.IsStockpiled(resource)) continue;
                bool isImported = _city.Commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.ImportAsNeeded;
                var stores = _city.Buildings().Where(b => (b.Type == BuildingCatalog.StorageYard && (!areFoods || isImported) || areFoods && b.Type == BuildingCatalog.Granary)
                    && Math.Max(Math.Abs(b.X - from.X), Math.Abs(b.Y - from.Y)) < FarthestStore && storage.StockOf(b, resource) >= Load);
                if (scene.Nearest(from.Road, stores) is { } store) found[resource] = store;
            }
            return found;
        }

        public void MoveBuyer(Figure buyer)
        {
            var bazaar = _city.Building(buyer.Building);
            if (!bazaar.InUse || bazaar.Recruiter != buyer.Id && bazaar.OtherBuyer != buyer.Id)
            {
                _city.DeleteFigure(buyer);
                return;
            }
            if (walking.Walk(buyer))
            {
                Walking.Animate(buyer, BuyerImage);
                return;
            }
            if (buyer.Action == ToStore && (BuyAt(buyer, bazaar) || buyer.HasBought && walking.Head(buyer, bazaar.Road, onRoads: true))) return;
            if (bazaar.OtherBuyer == buyer.Id) bazaar.OtherBuyer = 0;
            else bazaar.Recruiter = 0;
            _city.DeleteFigure(buyer); // the boys leave what they have when they get there
        }

        /// <summary>Takes what there is of what it wants, and goes to another store if something is missing. False to go back.</summary>
        private bool BuyAt(Figure buyer, Building bazaar)
        {
            var store = _city.Building(buyer.Target);
            bool areFoods = false;
            for (int i = 0; i < MostItems; i++)
            {
                if (ItemOf(buyer, i) is not { } resource) continue;
                areFoods |= resource <= Building.FoodKinds;
                if (!Storage.Has(store) || !store.InUse || _city.Commerce.IsStockpiled(resource)) continue;
                int missing = Missing(buyer, bazaar, i), most = resource <= Building.FoodKinds ? MostFoodLoads : MostGoodsLoads;
                int loads   = missing < 1 ? 0 : Math.Min(Math.Min(storage.StockOf(store, resource) / Load, most), missing / Load + 1);
                if (loads == 0) continue;
                storage.Take(store, resource, loads * Load);
                buyer.SetBought(i, buyer.Bought(i) + loads * Load);
                SendBoys(buyer, resource, loads);
            }
            buyer.StoresVisited++;
            if (buyer.StoresVisited < MostStores)
            {
                var sources = SourcesOf(bazaar, store, areFoods);
                foreach (int i in Enumerable.Range(0, MostItems).Where(i => Missing(buyer, bazaar, i) >= Load).OrderByDescending(i => Missing(buyer, bazaar, i) / Load))
                    if (sources.TryGetValue(ItemOf(buyer, i)!.Value, out var next) && next.Id != store.Id && walking.Head(buyer, next.Road, onRoads: true))
                    {
                        buyer.Target = next.Id;
                        return true;
                    }
            }
            buyer.Action = ToBazaar;
            return false;
        }

        private static int? ItemOf(Figure buyer, int item) => buyer.Wanted(item) is >= 0 and < Building.StockKinds and var slot ? Building.ResourceIn(slot) : null;

        /// <summary>How much more of one of its things the buyer wants.</summary>
        private static int Missing(Figure buyer, Building bazaar, int item)
        {
            if (ItemOf(buyer, item) is not { } resource) return 0;
            return (resource == Grain ? MostGrain : resource <= Building.FoodKinds ? EnoughFood : MostGoods) - bazaar.BazaarStock(resource) - buyer.Bought(item);
        }

        /// <summary>A line of boys behind the buyer, each with a load.</summary>
        private void SendBoys(Figure buyer, int resource, int loads)
        {
            int ahead = buyer.Id;
            for (int i = 0; i < loads && walking.Appear(Boy, buyer.At, FigureAction.Roaming) is { } boy; i++)
            {
                boy.Follows  = ahead;
                boy.Carries  = (byte)Building.SlotOf(resource);
                boy.Building = buyer.Building;
                boy.Image    = BoyImage;
                boy.IsHidden = true;
                ahead        = boy.Id;
            }
        }

        public void MoveBoy(Figure boy)
        {
            var ahead = _city.Figure(boy.Follows);
            if (boy.Follows == 0 || !ahead.InUse || ahead.Type is not (Buyer or Boy) || ahead.Action == Combat.Dying)
            {
                var bazaar = _city.Building(boy.Building);
                if (!ahead.InUse && bazaar is { InUse: true, Type: BuildingCatalog.Bazaar }) bazaar.AddToBazaar(Building.ResourceIn(boy.Carries), Load);
                _city.DeleteFigure(boy);
                return;
            }
            if (walking.Trail(boy, ahead.Previous)) Walking.Animate(boy, BoyImage);
            boy.IsHidden = boy.At == boy.Source || ahead.IsHidden;
        }

        public void MoveTrader(Figure trader)
        {
            var bazaar = _city.Building(trader.Building);
            if (!bazaar.InUse || bazaar.Walker != trader.Id && bazaar.OtherTrader != trader.Id)
            {
                _city.DeleteFigure(trader);
                return;
            }
            if (Walking.IsAtCrossing(trader)) // on the way back too
                foreach (var (house, cells) in scene.CellsAround(trader.At, Reach).Where(found => found.Building is { IsHouse: true, Population: > 0 }))
                {
                    bazaar.Find(cells);
                    Sell(bazaar, house);
                }
            if (walking.Patrol(trader, bazaar, FigureAction.Roaming)) Walking.Animate(trader, TraderImage);
            else
            {
                if (bazaar.OtherTrader == trader.Id) bazaar.OtherTrader = 0;
                else bazaar.Walker = 0;
                _city.DeleteFigure(trader);
            }
        }

        /// <summary>
        /// The house buys one kind of food more than the next level needs, and goods for two months. It takes some food
        /// each time, and of what is not grain or fish only half of that.
        /// </summary>
        private void Sell(Building bazaar, Building house)
        {
            var model = scene.Models.House(house.Level + 1);
            int kinds = model.Foods is > 0 and < MostKinds ? model.Foods + 1 : model.Foods;
            for (int food = 1; food <= Building.FoodKinds && kinds > 0; food++)
            {
                int stock = bazaar.BazaarStock(food), wanted = Math.Min(StockPerPerson * house.Population - house.FoodStock(food), BoughtPerPerson * house.Population);
                if (stock <= 0 || wanted <= 0) continue;
                bool isWhole = food is Grain or Fish;
                int sold = Math.Min(stock, isWhole ? wanted : wanted / 2);
                bazaar.AddToBazaar(food, -sold);
                house.AddFood(food, sold);
                kinds--;
            }
            foreach (var (resource, needed) in Goods)
            {
                if (needed(model) > 0) bazaar.SetDemand(resource, TimesAsked);
                int most = MonthsOfGoods * needed(model) * (house.Size > 1 ? PlotsOfLarge : 1);
                int sold = Math.Min(most - house.GoodStock(resource), bazaar.BazaarStock(resource));
                if (sold <= 0) continue;
                bazaar.AddToBazaar(resource, -sold);
                house.SetGoodStock(resource, house.GoodStock(resource) + sold);
            }
        }

        /// <summary>
        /// A month of meals: four people eat one unit, or five if a god helps, split between the kinds the house needs.
        /// </summary>
        public void Eat()
        {
            int share = TempleComplexes.FoodShare(_city);
            foreach (var house in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                int kinds = scene.Models.House(house.Level).Foods;
                if (kinds == 0) continue;
                int each = house.Population * share / 100 / kinds;
                byte eaten = 0;
                for (int food = 1; food <= Building.FoodKinds && eaten < kinds; food++)
                {
                    int stock = house.FoodStock(food);
                    if (stock <= 0) continue;
                    house.AddFood(food, -Math.Min(stock, each));
                    eaten++;
                }
                house.FoodsEaten = eaten;
            }
        }

        /// <summary>
        /// Goods run out twice a month: the larger houses use what the table says each time, and a plot only one, in the first.
        /// </summary>
        public void UseGoods(bool isFirst)
        {
            foreach (var house in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
                foreach (var (resource, needed) in Goods)
                {
                    int used = needed(scene.Models.House(house.Level));
                    if (house.Size == 1) used = isFirst ? Math.Min(used, 1) : 0;
                    if (used > 0) house.SetGoodStock(resource, Math.Max(0, house.GoodStock(resource) - used));
                }
        }
    }
}
