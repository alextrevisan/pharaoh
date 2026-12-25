using System;
using System.Linq;
using Pharaoh.Core.GameData;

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
        private const int MostMaterial = 200;
        private const int MostMoved = 400; // between stores

        /// <summary>Someone who takes things from a storage yard or granary to where they are needed, or brings them.</summary>
        public const int YardMan = 9;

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
                or BuildingCatalog.FishingWharf or BuildingCatalog.CopperMine or BuildingCatalog.GemMine or BuildingCatalog.GraniteQuarry or BuildingCatalog.Weaver or BuildingCatalog.Jeweler;

        public static int ProgressFor(int type) => BuildingCatalog.MaterialOf(type) == null ? RawProgress : WorkshopProgress;

        /// <summary>A day of work: each worker counts one. A full building stops until its man is back.</summary>
        public void Work()
        {
            foreach (var each in _city.Buildings().Where(b => Has(b) && !BuildingCatalog.IsFarm(b.Type) && b.Type != BuildingCatalog.FishingWharf && b.HasRoad).ToArray())
            {
                var maker = each;
                bool isWorkshop = BuildingCatalog.MaterialOf(maker.Type) != null;
                if (isWorkshop && maker.Goods < Carts.Load) continue;
                int full = ProgressFor(maker.Type);
                maker.Progress = Math.Min(full, maker.Progress + maker.Workers);
                bool isGathered = maker.Type == BuildingCatalog.ReedGatherer; // the loads come from the marsh, not from the work here
                if ((isGathered ? maker.Goods < Carts.Load : maker.Progress < full) || maker.Walker != 0 || !SendLoad(maker, Carts.Load)) continue;
                if (isGathered)
                {
                    maker.Goods -= Carts.Load;
                    continue;
                }
                maker.Progress = 0;
                if (isWorkshop) maker.Goods -= Carts.Load;
            }
        }

        public bool SendLoad(Building from, int amount)
        {
            if (walking.Appear(Carts.Man, from.Road, Waiting) is not { } man) return false;
            from.Walker   = man.Id;
            man.Building  = from.Id;
            man.Resource  = (byte)from.Output;
            man.Amount    = amount;
            man.Direction = 4;
            man.Image     = Carts.ManImage + man.Direction;
            Carts.Show(man);
            return true;
        }

        public void Move(Figure man)
        {
            var home = _city.Building(man.Building);
            if (!home.InUse || home.Walker != man.Id)
            {
                Forget(man);
                _city.DeleteFigure(man);
                return;
            }
            if (man.Action == Waiting)
            {
                if (++man.Wait < StepsBetweenTries) return;
                man.Wait = 0;
                Leave(man);
                return;
            }
            if (walking.Walk(man))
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
                if (home.HasRoad && walking.Head(man, home.Road, onRoads: true))
                {
                    man.Action = Returning;
                    return;
                }
            }
            home.Walker = 0;
            _city.DeleteFigure(man);
        }

        private void Leave(Figure man)
        {
            int resource = man.Resource;
            if (resource <= Building.FoodKinds) Try(ToGranary, b => b.Type == BuildingCatalog.Granary && storage.CanStore(b, resource));
            else if (!Try(ToWorkshop, b => Needs(b, resource)))
                Try(ToYard, b => b.Type == BuildingCatalog.StorageYard && storage.CanStore(b, resource));

            bool Try(FigureAction action, Func<Building, bool> fits)
            {
                if (scene.Nearest(man.At, _city.Buildings().Where(fits)) is not { } to || !walking.Head(man, to.Road, onRoads: true)) return false;
                man.Target = to.Id;
                man.Action = action;
                if (action == ToWorkshop) to.IsExpecting = true;
                return true;
            }
        }

        private bool Needs(Building workshop, int material) =>
            BuildingCatalog.SupplyOf(workshop.Type) == material && workshop.Goods < MostMaterial && !IsExpected(workshop);

        private bool IsExpected(Building workshop) => _city.Figures().Any(f => f.Target == workshop.Id
            && f is { Type: Carts.Man, Action: ToWorkshop } or { Type: YardMan, Action: FromYard });

        /// <summary>
        /// The man of a storage yard or granary goes for what it wants or, if there is nothing to get, takes material to
        /// the closest workshop that lacks it, food to a granary, or anywhere else what the orders say to get rid of.
        /// </summary>
        public void Send(Building store)
        {
            if (!Storage.Has(store) || store.Walker != 0) return;
            if (Services.DaysBetween(store.Workers * 100 / scene.Models[store.Type].Employees) is not { } days) return;
            if (++store.DaysSinceWalker <= days) return;
            store.DaysSinceWalker = 0;

            var orders = _city.OrdersOf(store);
            for (int resource = 1; resource < StorageOrders.Resources; resource++)
                if (orders?[resource] == StorageOrder.Get && storage.RoomFor(store, resource) >= Carts.Load && Fetch(store, resource)) return;

            var stock = Enumerable.Range(1, StorageOrders.Resources - 1).Where(resource => storage.StockOf(store, resource) > 0).ToArray();
            if (store.Type == BuildingCatalog.StorageYard)
                foreach (int resource in stock)
                {
                    if (storage.StockOf(store, resource) >= Carts.Load && scene.Nearest(store.Road, _city.Buildings().Where(b => Needs(b, resource))) is { } workshop
                        && Take(store, resource, Carts.Load, workshop))
                    {
                        workshop.IsExpecting = true;
                        return;
                    }
                    if (resource <= Building.FoodKinds && orders?[resource] != StorageOrder.Get && TakeToStore(store, resource, b => b.Type == BuildingCatalog.Granary)) return;
                }
            foreach (int resource in stock)
                if (orders?[resource] == StorageOrder.Empty && TakeToStore(store, resource, Storage.Has)) return;
        }

        /// <summary>Someone goes empty to the closest store that can spare the resource.</summary>
        private bool Fetch(Building store, int resource)
        {
            var others = _city.Buildings().Where(b => Storage.Has(b) && b.Id != store.Id && storage.StockOf(b, resource) >= Carts.Load
                && _city.OrdersOf(b)?[resource] != StorageOrder.Get);
            return scene.Nearest(store.Road, others) is { } source
                && Start(store, source, resource, resource <= Building.FoodKinds ? ToGetFood : ToGetGoods) != null;
        }

        private bool TakeToStore(Building store, int resource, Func<Building, bool> fits) =>
            scene.Nearest(store.Road, _city.Buildings().Where(b => b.Id != store.Id && fits(b) && storage.CanStore(b, resource))) is { } to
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
                _city.DeleteFigure(man);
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
            _city.DeleteFigure(man);
        }

        private void Pick(Figure man, Building store, Building source)
        {
            if (source.InUse && Storage.Has(source))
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
            if (!workshop.InUse || BuildingCatalog.SupplyOf(workshop.Type) != man.Resource) return;
            workshop.IsExpecting = false;
            workshop.Goods      += man.Amount;
            man.Amount           = 0;
            Supplied?.Invoke(workshop.Type);
        }

        private void Forget(Figure man)
        {
            var target = _city.Building(man.Target);
            if (man is { Type: Carts.Man, Action: ToWorkshop } or { Type: YardMan, Action: FromYard } && target.InUse) target.IsExpecting = false;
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
