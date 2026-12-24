using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The way of the food: delivery men take it from where it is made to a granary, buyers from there to a bazaar, and
    /// traders from the bazaar to the houses, which eat it twice a month.
    /// </summary>
    internal class Food(CityScene scene, Walking walking)
    {
        public const int DeliveryMan = 4, Trader = 26, Buyer = 39;

        private const FigureAction Delivering = (FigureAction)10, BackFromDelivery = (FigureAction)15;
        private const FigureAction ToGranary = (FigureAction)8, ToBazaar = (FigureAction)9;
        private const int DeliveryImage = 3235, TraderImage = 1776, BuyerImage = 1672;
        private const int Carts = 5459, ImagesPerCart = 8; // empty, and then one for each resource
        // One for each direction, as in the saved games.
        private static readonly (sbyte X, sbyte Y)[] CartOffsets = [(13, -7), (18, -1), (12, 7), (0, 11), (-13, 6), (-18, -1), (-13, -7), (0, -12)];
        private const int Load = 100, MostBought = 800, FullBazaar = 2000;
        private const int TraderLength = 384, Reach = 2;
        private const int FullAccess = 50, StockPerPerson = 4;

        private readonly SavedCity _city = scene.City;

        /// <summary>Food in the granary that received the last delivery.</summary>
        public event Action<int>? Stored;

        public void Send(Building building)
        {
            if (building.Goods >= Load && building.Output is >= 1 and <= Building.FoodKinds && building.Walker == 0) SendDelivery(building);
            if (building.Type == BuildingCatalog.Bazaar && building.Workers > 0) SendFrom(building);
        }

        private void SendDelivery(Building building)
        {
            var granary = ClosestGranary(building, granary => granary is { GranarySpace: >= Load, Workers: > 0 });
            if (granary is not { } to || Start(DeliveryMan, building, to.Road, Delivering, DeliveryImage) is not { } man) return;
            building.Goods -= Load;
            building.Walker = man.Id;
            man.Target      = to.Id;
            man.Resource    = (byte)building.Output;
            man.Amount      = Load;
        }

        /// <summary>The nearest one by road that fits, or null.</summary>
        private Building? ClosestGranary(Building from, Func<Building, bool> fits)
        {
            var granaries = _city.Buildings().Where(b => b.Type == BuildingCatalog.Granary && b.HasRoad && fits(b)).ToArray();
            if (granaries.Length == 0) return null;
            var distances = Paths.DistancesFrom(scene.Map, from.Road, onRoads: true);
            var near = granaries.Where(b => distances[b.Road.X, b.Road.Y] > 0).ToArray();
            return near.Length == 0 ? null : near.MinBy(b => distances[b.Road.X, b.Road.Y]);
        }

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
                Walking.Animate(man, DeliveryImage);
                int side = man.Direction % ImagesPerCart;
                man.CartImage  = Carts + ImagesPerCart * CartsPerResource(man.Resource) + side;
                man.CartOffset = CartOffsets[side];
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

        // Each resource has three sizes of cart, except for the empty one.
        private static int CartsPerResource(int resource) => resource == 0 ? 0 : resource * 3 - 2;

        private void Unload(Figure man)
        {
            var granary = _city.Building(man.Target);
            if (granary is not { InUse: true, Type: BuildingCatalog.Granary } || granary.GranarySpace < man.Amount) return;
            granary.GranarySpace -= man.Amount;
            granary.AddToGranary(man.Resource, man.Amount);
            man.Resource = 0;
            man.Amount   = 0;
            Stored?.Invoke(GranaryCapacity - granary.GranarySpace);
        }

        public const int GranaryCapacity = 3200;

        private void SendFrom(Building bazaar)
        {
            int staff = bazaar.Workers * 100 / scene.Models[bazaar.Type].Employees;
            if (Services.DaysBetween(staff) is not { } days || ++bazaar.DaysSinceWalker <= days) return;
            bazaar.DaysSinceWalker = 0;
            // Buyers and recruiters take turns.
            if (bazaar.Recruiter == 0) SendBuyer(bazaar);
            if (bazaar.Walker != 0 || walking.Appear(Trader, bazaar.Road, FigureAction.Roaming) is not { } trader) return;
            bazaar.Walker = trader.Id;
            trader.Image  = TraderImage;
            walking.StartRoaming(trader, bazaar, TraderLength);
        }

        private void SendBuyer(Building bazaar)
        {
            foreach (int food in Enumerable.Range(1, Building.FoodKinds).Where(food => bazaar.BazaarStock(food) <= FullBazaar - Load)
                         .OrderBy(bazaar.BazaarStock))
            {
                if (ClosestGranary(bazaar, granary => granary.GranaryStock(food) >= Load) is not { } granary) continue;
                if (Start(Buyer, bazaar, granary.Road, ToGranary, BuyerImage) is not { } buyer) return;
                bazaar.Recruiter = buyer.Id;
                buyer.Target     = granary.Id;
                buyer.Wanted     = food;
                return;
            }
        }

        public void MoveBuyer(Figure buyer)
        {
            var bazaar = _city.Building(buyer.Building);
            if (!bazaar.InUse || bazaar.Recruiter != buyer.Id)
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
                Buy(buyer, bazaar);
                if (walking.Head(buyer, bazaar.Road, onRoads: true))
                {
                    buyer.Action = ToBazaar;
                    return;
                }
            }
            else if (buyer.Bought > 0) bazaar.AddToBazaar(buyer.Wanted, buyer.Bought);
            bazaar.Recruiter = 0;
            _city.DeleteFigure(buyer);
        }

        private void Buy(Figure buyer, Building bazaar)
        {
            var granary = _city.Building(buyer.Target);
            if (granary is not { InUse: true, Type: BuildingCatalog.Granary }) return;
            int most  = Math.Min(MostBought, FullBazaar - bazaar.BazaarStock(buyer.Wanted));
            int taken = Math.Min(granary.GranaryStock(buyer.Wanted), most) / Load * Load;
            granary.AddToGranary(buyer.Wanted, -taken);
            granary.GranarySpace += taken;
            buyer.Bought = taken;
        }

        public void MoveTrader(Figure trader)
        {
            var bazaar = _city.Building(trader.Building);
            if (!bazaar.InUse || bazaar.Walker != trader.Id)
            {
                _city.DeleteFigure(trader);
                return;
            }
            if (trader.Action == FigureAction.Roaming && Walking.IsAtCrossing(trader))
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
            house.BazaarAccess = FullAccess;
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
        }

        /// <summary>Half a month of meals: each person eats half a unit, split between the kinds the house needs.</summary>
        public void Eat()
        {
            foreach (var house in _city.Buildings().Where(b => b is { IsHouse: true, Population: > 0 }))
            {
                int kinds = scene.Models.House(house.Level).Foods;
                if (kinds == 0) continue;
                int each = Math.Max(1, house.Population / 2 / kinds);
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
    }
}
