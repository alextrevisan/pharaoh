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
        public const int Trader = 26, Buyer = 39;

        private const FigureAction Delivering = (FigureAction)10, BackFromDelivery = (FigureAction)15;
        private const FigureAction ToGranary = (FigureAction)8, ToBazaar = (FigureAction)9;
        private const int TraderImage = 1776, BuyerImage = 1672;
        private const int Load = Carts.Load, MostBought = 800, MostGoods = 400;
        // What a bazaar has before it goes for more. Only food goes up to the second one.
        private const int LowStock = 50, EnoughFood = 600, DaysBetweenBuyers = 8;
        private const int TraderLength = 384, Reach = 2;
        private const int StockPerPerson = 4, GoodsPerCell = 2, PeoplePerMeal = 4;

        /// <summary>What houses need besides food, and how much of it a level asks for.</summary>
        private static readonly (int Resource, Func<HouseModel, int> Needed)[] Goods =
            [(Building.Beer, level => level.Beer), (Building.Pottery, level => level.Pottery),
             (Building.Linen, level => level.Linen), (Building.Luxuries, level => level.Luxuries)];

        private readonly SavedCity _city = scene.City;

        /// <summary>Food in the granary that received the last delivery.</summary>
        public event Action<int>? Stored;

        public void Send(Building building)
        {
            if (building.Goods >= Load && building.Output is >= 1 and <= Building.FoodKinds && BuildingCatalog.MaterialOf(building.Type) == null && building.Walker == 0) SendDelivery(building);
            if (building.Type == BuildingCatalog.Bazaar && building.Workers > 0) SendFrom(building);
        }

        private void SendDelivery(Building building)
        {
            var granary = ClosestGranary(building, granary => storage.CanStore(granary, building.Output) && storage.RoomFor(granary, building.Output) >= Load);
            if (granary is not { } to || Start(Carts.Man, building, to.Road, Delivering, Carts.ManImage) is not { } man) return;
            building.Goods -= Load;
            building.Walker = man.Id;
            man.Target      = to.Id;
            man.Resource    = (byte)building.Output;
            man.Amount      = Load;
        }

        /// <summary>The nearest one by road that fits, or null.</summary>
        private Building? ClosestGranary(Building from, Func<Building, bool> fits) =>
            scene.Nearest(from.Road, _city.Buildings().Where(b => b.Type == BuildingCatalog.Granary && fits(b)));

        private Building? ClosestWith(Building bazaar, int resource) => resource > Building.FoodKinds
            ? scene.Nearest(bazaar.Road, _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard && storage.StockOf(b, resource) >= Load))
            : ClosestGranary(bazaar, granary => granary.GranaryStock(resource) >= Load);

        /// <summary>Some house needs it to stay as it is or to evolve.</summary>
        private bool IsWanted(Func<HouseModel, int> needed) =>
            _city.Buildings().Any(b => b is { IsHouse: true, Population: > 0 } && needed(scene.Models.House(b.Level + 1)) > 0);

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
                if (walking.Appear(Trader, bazaar.Road, FigureAction.Roaming) is { } trader)
                {
                    bazaar.Walker = trader.Id;
                    trader.Image  = TraderImage;
                    walking.StartRoaming(trader, bazaar, TraderLength);
                }
            }
            // The buyers of each bazaar have their days to leave. The first one takes turns with the recruiter.
            if (_city.CurrentDay % DaysBetweenBuyers != bazaar.Id % DaysBetweenBuyers) return;
            if (bazaar.Recruiter == 0) bazaar.Recruiter = SendBuyer(bazaar);
            if (bazaar.OtherBuyer == 0) bazaar.OtherBuyer = SendBuyer(bazaar);
        }

        /// <summary>The number of the buyer that leaves, or zero.</summary>
        private int SendBuyer(Building bazaar)
        {
            var expected = _city.Figures().Where(f => f.Type == Buyer && f.Building == bazaar.Id).Select(f => Building.ResourceIn(f.Wanted)).ToHashSet();
            var goods = Enumerable.Range(1, Building.FoodKinds).Where(food => bazaar.BazaarStock(food) < EnoughFood);
            goods = goods.Concat(Goods.Where(good => bazaar.BazaarStock(good.Resource) < LowStock && IsWanted(good.Needed)).Select(good => good.Resource));
            // First what is missing, then what is about to be, and then more food.
            foreach (int resource in goods.Where(r => _city.Accepts(bazaar, r) && !expected.Contains(r)).OrderBy(r => bazaar.BazaarStock(r) is var stock && stock == 0 ? 0 : stock < LowStock ? 1 : 2).ThenBy(bazaar.BazaarStock))
            {
                if (ClosestWith(bazaar, resource) is not { } source) continue;
                if (Start(Buyer, bazaar, source.Road, ToGranary, BuyerImage) is not { } buyer) return 0;
                buyer.Target     = source.Id;
                buyer.Wanted     = Building.SlotOf(resource);
                return buyer.Id;
            }
            return 0;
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
            if (buyer.Action == ToGranary)
            {
                Buy(buyer);
                if (walking.Head(buyer, bazaar.Road, onRoads: true))
                {
                    buyer.Action = ToBazaar;
                    return;
                }
            }
            else if (buyer.Bought > 0) bazaar.AddToBazaar(Building.ResourceIn(buyer.Wanted), buyer.Bought);
            if (bazaar.OtherBuyer == buyer.Id) bazaar.OtherBuyer = 0;
            else bazaar.Recruiter = 0;
            _city.DeleteFigure(buyer);
        }

        private void Buy(Figure buyer)
        {
            var granary  = _city.Building(buyer.Target);
            int resource = Building.ResourceIn(buyer.Wanted);
            if (!granary.InUse) return;
            if (resource > Building.FoodKinds)
            {
                if (granary.Type == BuildingCatalog.StorageYard) buyer.Bought = storage.Take(granary, resource, MostGoods);
                return;
            }
            if (granary.Type != BuildingCatalog.Granary) return;
            buyer.Bought = storage.Take(granary, resource, Math.Min(granary.GranaryStock(resource), MostBought) / Load * Load);
        }

        public void MoveTrader(Figure trader)
        {
            var bazaar = _city.Building(trader.Building);
            if (!bazaar.InUse || bazaar.Walker != trader.Id)
            {
                _city.DeleteFigure(trader);
                return;
            }
            if (Walking.IsAtCrossing(trader)) // on the way back too
                foreach (var house in scene.BuildingsAround(trader.At.X, trader.At.Y, 1, Reach).Where(b => b is { IsHouse: true, Population: > 0 }))
                    Sell(bazaar, house);
            if (walking.Patrol(trader, bazaar, FigureAction.Roaming)) Walking.Animate(trader, TraderImage);
            else
            {
                bazaar.Walker = 0;
                _city.DeleteFigure(trader);
            }
        }

        /// <summary>The house stocks as many kinds of food as the next level needs, enough for two months.</summary>
        private void Sell(Building bazaar, Building house)
        {
            int kinds = scene.Models.House(house.Level + 1).Foods, most = StockPerPerson * Math.Max(house.HighestPopulation, house.Population);
            var foods = Enumerable.Range(1, Building.FoodKinds).Where(food => bazaar.BazaarStock(food) > 0)
                .OrderByDescending(food => house.FoodStock(food) > 0).ThenByDescending(bazaar.BazaarStock).Take(kinds);
            foreach (int food in foods.ToArray())
            {
                int sold = Math.Min(most - house.FoodStock(food), bazaar.BazaarStock(food));
                if (sold <= 0) continue;
                bazaar.AddToBazaar(food, -sold);
                house.AddFood(food, sold);
            }
            foreach (var (resource, needed) in Goods)
            {
                if (needed(scene.Models.House(house.Level + 1)) == 0) continue;
                int sold = Math.Min(GoodsPerCell * house.Size * house.Size - house.GoodStock(resource), bazaar.BazaarStock(resource));
                if (sold <= 0) continue;
                bazaar.AddToBazaar(resource, -sold);
                house.SetGoodStock(resource, house.GoodStock(resource) + sold);
            }
        }

        /// <summary>
        /// A month of meals: four people eat one unit, split between the kinds the house needs. Some of the goods
        /// run out at the same time.
        /// </summary>
        public void Eat()
        {
            foreach (var house in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                UseGoods(house);
                int kinds = scene.Models.House(house.Level).Foods;
                if (kinds == 0) continue;
                int each = house.Population / PeoplePerMeal / kinds;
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

        private void UseGoods(Building house)
        {
            foreach (var (resource, needed) in Goods)
                if (needed(scene.Models.House(house.Level)) > 0) house.SetGoodStock(resource, Math.Max(0, house.GoodStock(resource) - house.Size));
        }
    }
}
