using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Raw materials and workshops, which make a little every day, and the men who take the loads to where they are
    /// needed: a workshop, a storage yard or, for food, a granary.
    /// </summary>
    internal class Industry(CityScene scene, Walking walking, Storage storage)
    {
        private const FigureAction Waiting = (FigureAction)8, ToYard = (FigureAction)9, ToGranary = (FigureAction)10,
            ToWorkshop = (FigureAction)11, Returning = (FigureAction)15;
        // Of the men of the yards and granaries.
        private const FigureAction FromYard = (FigureAction)9, BackToYard = (FigureAction)11, ToGetFood = (FigureAction)12, BackWithFood = (FigureAction)13,
            ToGetGoods = (FigureAction)14, BackWithGoods = (FigureAction)15;
        private const int StepsBetweenTries = 30;
        private const int StrawPerLoad = 25;
        private const int LeastStaff = 50; // percent, for a yard or granary to send anyone
        private const int MostMoved = 400; // between stores

        /// <summary>Someone who takes things from a storage yard or granary to where they are needed, or brings them.</summary>
        public const int YardMan = FigureType.YardMan;

        /// <summary>The progress a load takes. Workshops use one load of material for each they make.</summary>
        public const int RawProgress = 200, WorkshopProgress = 400;

        private readonly SavedCity _city = scene.City;

        /// <summary>A resource got to a granary or a storage yard, which has this much of it now.</summary>
        public event Action<int, int>? Stored;
        /// <summary>A workshop or school of this type got its material.</summary>
        public event Action<int>? Supplied;

        /// <summary>The man belongs to a building whose loads this part moves.</summary>
        public static bool Has(Building building) =>
            BuildingCatalog.IsFarm(building.Type) || building.Type is BuildingCatalog.ClayPit or BuildingCatalog.Potter
                or BuildingCatalog.Brewery or BuildingCatalog.ReedGatherer or BuildingCatalog.PapyrusMaker or BuildingCatalog.Weaponsmith
                or BuildingCatalog.HuntingLodge or BuildingCatalog.FishingWharf or BuildingCatalog.Weaver or BuildingCatalog.Jeweler
                or BuildingCatalog.WoodCutter or BuildingCatalog.Brickworks or BuildingCatalog.ChariotMaker or BuildingCatalog.CattleRanch
                or BuildingCatalog.CarpentersGuild or BuildingCatalog.ArtisansGuild or BuildingCatalog.LampMaker or BuildingCatalog.PaintMaker || BuildingCatalog.IsMine(building.Type) && building.Type != BuildingCatalog.GoldMine;

        /// <summary>Whether the way back to a building is closed, as that to the farms of the floodplain when the water comes.</summary>
        public Func<Building, bool> IsCutOff { private get; set; } = _ => false;

        public static int ProgressFor(int type) => BuildingCatalog.MaterialOf(type) == null ? RawProgress : WorkshopProgress;

        /// <summary>A day of work: each worker counts one. A full building stops until its man is back.</summary>
        public void Work()
        {
            foreach (var each in _city.Buildings().Where(b => Has(b) && !BuildingCatalog.IsFarm(b.Type) && b.Type is not (BuildingCatalog.FishingWharf or BuildingCatalog.HuntingLodge) && b.HasRoad).ToArray())
            {
                var maker = each;
                bool isWorkshop = BuildingCatalog.MaterialOf(maker.Type) != null;
                int other = BuildingCatalog.OtherSupplyOf(maker.Type) == null ? 0 : maker.Type == BuildingCatalog.Brickworks ? StrawPerLoad : Carts.Load;
                if (isWorkshop && maker.Goods < Carts.Load || maker.OtherGoods < other) continue;
                int full = ProgressFor(maker.Type);
                maker.Progress = Math.Min(full, maker.Progress + maker.Workers + (TempleComplexes.HelpsMaker(_city, maker.Type) ? maker.Workers / 2 : 0));
                if (maker.Type is BuildingCatalog.CarpentersGuild or BuildingCatalog.ArtisansGuild) continue; // its people take the work out
                bool isGathered = maker.Type is BuildingCatalog.ReedGatherer or BuildingCatalog.WoodCutter; // the loads come from outside, not from the work here
                if ((isGathered ? maker.Goods < Carts.Load : maker.Progress < full) || maker.Walker != 0 || !SendLoad(maker, Carts.Load)) continue;
                if (isGathered)
                {
                    maker.Goods -= Carts.Load;
                    continue;
                }
                maker.Progress = 0;
                if (isWorkshop) maker.Goods -= Carts.Load;
                maker.OtherGoods -= other;
            }
        }

        /// <summary>What it makes comes from its type: some missions start with wharves that do not say it.</summary>
        public bool SendLoad(Building from, int amount)
        {
            if (Send(from, BuildingCatalog.ResourceOf(from.Type), amount) is not { } man) return false;
            from.Walker = man.Id;
            return true;
        }

        /// <summary>The straw of a grain farm goes by itself, a load for each harvest.</summary>
        public void SendStraw(Building farm)
        {
            if (farm.StrawMan == 0 && Send(farm, BuildingCatalog.Straw, Carts.Load) is { } man) farm.StrawMan = man.Id;
        }

        private Figure? Send(Building from, int resource, int amount)
        {
            if (walking.Appear(Carts.Man, from.Road, Waiting) is not { } man) return null;
            man.Building  = from.Id;
            man.Resource  = (byte)resource;
            man.Amount    = amount;
            man.Wait      = StepsBetweenTries; // ready to leave: only those who found no place wait
            man.Direction = 4;
            man.Image     = Carts.ManImage + man.Direction;
            Carts.Show(man);
            return man;
        }

        public void Move(Figure man)
        {
            var home = _city.Building(man.Building);
            bool isWithStraw = home.Type == BuildingCatalog.GrainFarm && home.StrawMan == man.Id;
            if (!home.InUse || home.Walker != man.Id && !isWithStraw)
            {
                Forget(man);
                _city.FigureStore.Delete(man);
                return;
            }
            if (man.Action == Waiting)
            {
                if (++man.Wait < StepsBetweenTries) return;
                man.Wait = 0;
                Leave(man);
                return;
            }
            bool isGone = man.Action == Returning && IsCutOff(home);
            if (!isGone && walking.Walk(man))
            {
                Walking.Animate(man, Carts.ManImage);
                Carts.Show(man);
                return;
            }
            if (man.Action != Returning)
            {
                Unload(man);
                Carts.Show(man);
                if (man.Amount > 0)
                {
                    man.Action = Waiting; // it did not all fit: looks for another place from here
                    return;
                }
                if (!IsCutOff(home) && home.HasRoad && walking.Head(man, home.Road, onRoads: true))
                {
                    man.Action = Returning;
                    return;
                }
            }
            if (isWithStraw) home.StrawMan = 0;
            else home.Walker = 0;
            _city.FigureStore.Delete(man);
        }

        private void Leave(Figure man)
        {
            int resource = man.Resource;
            // Yards come first for food too, but only those told to take it do.
            if (Try(ToWorkshop, b => Needs(b, resource), near => ShortestOf(near, resource))
                || Try(ToYard, b => b.Type == BuildingCatalog.StorageYard && storage.CanReceive(b, resource))) return;
            if (resource <= Building.FoodKinds) Try(ToGranary, b => b.Type == BuildingCatalog.Granary && storage.CanReceive(b, resource) && b.GranarySpace >= Carts.Load);

            bool Try(FigureAction action, Func<Building, bool> fits, Func<Building[], Building[]>? narrow = null)
            {
                if (scene.Nearest(man.At, _city.Buildings().Where(fits), narrow) is not { } to || !walking.Head(man, to.Road, onRoads: true)) return false;
                man.Target = to.Id;
                man.Action = action;
                if (action == ToWorkshop) to.Expect(resource, 1);
                return true;
            }
        }

        /// <summary>There is room for another load, besides those on the way.</summary>
        private bool Needs(Building workshop, int material) => Takes(workshop, material)
            && workshop.StockOf(material) + (ComingTo(workshop, material) + 1) * Carts.Load <= BuildingCatalog.RoomForSupplies(workshop.Type);

        /// <summary>
        /// Those with the least material, so that all get their share. Of those with the same, one that expects more loads
        /// than the first with that little is left out.
        /// </summary>
        private Building[] ShortestOf(Building[] workshops, int material)
        {
            var shortest = new List<Building>();
            int least = int.MaxValue, coming = int.MaxValue;
            foreach (var workshop in workshops)
            {
                int stock = workshop.StockOf(material), expected = ComingTo(workshop, material);
                if (expected > coming || stock > least) continue;
                if (stock < least)
                {
                    shortest.Clear();
                    (least, coming) = (stock, expected);
                }
                shortest.Add(workshop);
            }
            return shortest.ToArray();
        }

        private static bool Takes(Building workshop, int material) =>
            BuildingCatalog.SupplyOf(workshop.Type) == material || BuildingCatalog.OtherSupplyOf(workshop.Type) == material;

        private int ComingTo(Building workshop, int material) => _city.Figures().Count(f => f.Target == workshop.Id && f.Resource == material
            && f is { Type: Carts.Man, Action: ToWorkshop } or { Type: YardMan, Action: FromYard });

        /// <summary>
        /// The man of a storage yard or granary goes for what it wants or, if there is nothing to get, takes material to
        /// a workshop that lacks it, food to a granary, or anywhere else what the orders say to get rid of.
        /// </summary>
        public void Send(Building store)
        {
            if (!Storage.Has(store) || store.Walker != 0 || store.Workers * 100 / Math.Max(1, scene.Models[store.Type].Employees) < LeastStaff) return;

            var orders = _city.OrdersOf(store);
            for (int resource = 1; resource < StorageOrders.Resources; resource++)
                if (orders?[resource] == StorageOrder.Get && storage.RoomFor(store, resource) >= Carts.Load && Fetch(store, resource)) return;

            var stock = Enumerable.Range(1, StorageOrders.Resources - 1).Where(resource => storage.StockOf(store, resource) > 0).ToArray();
            if (store.Type == BuildingCatalog.StorageYard)
            {
                foreach (int food in stock.Where(resource => resource <= Building.FoodKinds && storage.Lets(store, StoreUsers.Workshops)))
                    if (orders?[food] != StorageOrder.Get && TakeToStore(store, food, b => b.Type == BuildingCatalog.Granary)) return;
                // What the first workshop of the city that lacks something needs, but the one with the least of it gets it.
                foreach (int material in _city.Buildings().SelectMany(b => stock.Where(resource => Needs(b, resource) && Serves(b))).Distinct().ToArray())
                    if (scene.Nearest(store.Road, _city.Buildings().Where(b => Needs(b, material) && Serves(b)), near => ShortestOf(near, material)) is { } workshop
                        && Take(store, material, Carts.Load, workshop))
                    {
                        workshop.Expect(material, 1);
                        return;
                    }
            }
            foreach (int resource in stock)
                if (orders?[resource] == StorageOrder.Empty && TakeToStore(store, resource, Storage.Has)) return;

            bool Serves(Building workshop) => storage.Lets(store, workshop.Type == BuildingCatalog.Recruiter ? StoreUsers.Recruiters : StoreUsers.Workshops);
        }

        /// <summary>Someone goes empty to the closest store that can spare the resource.</summary>
        private bool Fetch(Building store, int resource)
        {
            var others = _city.Buildings().Where(b => Storage.Has(b) && b.Id != store.Id && storage.StockOf(b, resource) >= Carts.Load
                && _city.OrdersOf(b)?[resource] != StorageOrder.Get && storage.Lets(b, StoreUsers.Stores));
            return scene.Nearest(store.Road, others) is { } source
                && Start(store, source, resource, resource <= Building.FoodKinds ? ToGetFood : ToGetGoods) != null;
        }

        private bool TakeToStore(Building store, int resource, Func<Building, bool> fits) =>
            scene.Nearest(store.Road, _city.Buildings().Where(b => b.Id != store.Id && fits(b) && storage.CanReceive(b, resource))) is { } to
            && Take(store, resource, Math.Min(MostMoved, storage.RoomFor(to, resource)), to);

        private bool Take(Building store, int resource, int amount, Building to)
        {
            if (Start(store, to, resource, FromYard) is not { } man) return false;
            man.Amount = storage.Take(store, resource, amount);
            Carts.Show(man);
            return true;
        }

        private Figure? Start(Building store, Building to, int resource, FigureAction action)
        {
            if (walking.Appear(YardMan, store.Road, action) is not { } man) return null;
            if (!walking.Head(man, to.Road, onRoads: true))
            {
                _city.FigureStore.Delete(man);
                return null;
            }
            (man.Building, man.Target, man.Resource) = (store.Id, to.Id, (byte)resource);
            man.Image    = Carts.ManImage + man.Direction;
            store.Walker = man.Id;
            Carts.Show(man);
            return man;
        }

        public void MoveYardMan(Figure man)
        {
            var store = _city.Building(man.Building);
            if (store.InUse && store.Walker == man.Id)
            {
                if (walking.Walk(man))
                {
                    Walking.Animate(man, Carts.ManImage);
                    Carts.Show(man);
                    return;
                }
                if (man.Action is FromYard or ToGetFood or ToGetGoods)
                {
                    var there = _city.Building(man.Target);
                    if (man.Action != FromYard) Pick(man, store, there);
                    else if (Storage.Has(there)) man.Amount -= Put(there, man.Resource, man.Amount);
                    else Deliver(man, there);
                    if (store.HasRoad && walking.Head(man, store.Road, onRoads: true))
                    {
                        man.Action = man.Action == ToGetFood ? BackWithFood : man.Action == ToGetGoods ? BackWithGoods : BackToYard;
                        return;
                    }
                }
                // What he got or, if nobody took it, what he had.
                if (man.Amount > 0) Put(store, man.Resource, man.Amount);
                store.Walker = 0;
            }
            else Forget(man);
            _city.FigureStore.Delete(man);
        }

        private void Pick(Figure man, Building store, Building source)
        {
            if (source.InUse && Storage.Has(source) && storage.Lets(source, StoreUsers.Stores))
                man.Amount = storage.Take(source, man.Resource, Math.Min(MostMoved, storage.RoomFor(store, man.Resource)));
        }

        /// <summary>He is out for something, not taking it away.</summary>
        public static bool IsGetting(Figure man) => man.Action is ToGetFood or ToGetGoods or BackWithFood or BackWithGoods;

        private int Put(Building store, int resource, int amount)
        {
            if (!store.InUse) return 0;
            int fits = storage.Add(store, resource, amount);
            if (fits > 0) Stored?.Invoke(resource, storage.StockOf(store, resource));
            return fits;
        }

        private void Deliver(Figure man, Building workshop)
        {
            if (!workshop.InUse || !Takes(workshop, man.Resource)) return;
            workshop.Expect(man.Resource, -1);
            workshop.Store(man.Resource, man.Amount);
            man.Amount           = 0;
            Supplied?.Invoke(workshop.Type);
        }

        private void Forget(Figure man)
        {
            var target = _city.Building(man.Target);
            if (man is { Type: Carts.Man, Action: ToWorkshop } or { Type: YardMan, Action: FromYard } && target.InUse) target.Expect(man.Resource, -1);
        }

        private void Unload(Figure man)
        {
            var to = _city.Building(man.Target);
            if (!to.InUse) return;
            if (man.Action == ToWorkshop) Deliver(man, to);
            else if (Storage.Has(to)) man.Amount -= Put(to, man.Resource, man.Amount);
        }
    }
}
