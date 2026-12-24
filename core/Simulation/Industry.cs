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
        private const FigureAction FromYard = (FigureAction)9, BackToYard = (FigureAction)11; // of the men of the yards
        private const int StepsBetweenTries = 30;
        private const int MostMaterial = 200;

        /// <summary>Someone who takes material from a storage yard to a workshop.</summary>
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
                or BuildingCatalog.Brewery or BuildingCatalog.ReedGatherer or BuildingCatalog.PapyrusMaker;

        public static int ProgressFor(int type) => BuildingCatalog.MaterialOf(type) == null ? RawProgress : WorkshopProgress;

        /// <summary>A day of work: each worker counts one. A full building stops until its man is back.</summary>
        public void Work()
        {
            foreach (var each in _city.Buildings().Where(b => Has(b) && !BuildingCatalog.IsFarm(b.Type) && b.HasRoad).ToArray())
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
            if (resource <= Building.FoodKinds) Try(ToGranary, b => b.Type == BuildingCatalog.Granary && b is { Workers: > 0, GranarySpace: > 0 } && _city.Accepts(b, resource));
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
            BuildingCatalog.MaterialOf(workshop.Type) == material && workshop.Goods < MostMaterial && !IsExpected(workshop);

        private bool IsExpected(Building workshop) => _city.Figures().Any(f => f.Target == workshop.Id
            && f is { Type: Carts.Man, Action: ToWorkshop } or { Type: YardMan, Action: FromYard });

        /// <summary>A storage yard takes a load of material to the closest workshop that lacks it.</summary>
        public void Send(Building yard)
        {
            if (yard.Type != BuildingCatalog.StorageYard || yard.Walker != 0) return;
            if (Services.DaysBetween(yard.Workers * 100 / scene.Models[yard.Type].Employees) is not { } days) return;
            if (++yard.DaysSinceWalker <= days) return;
            yard.DaysSinceWalker = 0;
            foreach (int material in storage.SpacesOf(yard).Where(space => space.Goods > 0).Select(space => space.Stored).Distinct().ToArray())
            {
                if (storage.StockOf(yard, material) < Carts.Load) continue;
                if (scene.Nearest(yard.Road, _city.Buildings().Where(b => Needs(b, material))) is not { } workshop) continue;
                if (walking.Appear(YardMan, yard.Road, FromYard) is not { } man) return;
                if (!walking.Head(man, workshop.Road, onRoads: true))
                {
                    _city.DeleteFigure(man);
                    continue;
                }
                (man.Building, man.Target, man.Resource) = (yard.Id, workshop.Id, (byte)material);
                man.Amount = storage.Take(yard, material, Carts.Load);
                man.Image  = Carts.ManImage + man.Direction;
                Carts.Show(man);
                yard.Walker = man.Id;
                workshop.IsExpecting = true;
                return;
            }
        }

        public void MoveYardMan(Figure man)
        {
            var yard = _city.Building(man.Building);
            if (yard.InUse && yard.Walker == man.Id)
            {
                if (walking.Walk(man))
                {
                    Walking.Animate(man, Carts.ManImage);
                    Carts.Show(man);
                    return;
                }
                if (man.Action == FromYard)
                {
                    Deliver(man, _city.Building(man.Target));
                    if (yard.HasRoad && walking.Head(man, yard.Road, onRoads: true))
                    {
                        man.Action = BackToYard;
                        return;
                    }
                }
                // What the workshop did not take, as it is gone, goes back.
                if (man.Amount > 0) storage.Add(yard, man.Resource, man.Amount);
                yard.Walker = 0;
            }
            else Forget(man);
            _city.DeleteFigure(man);
        }

        private void Deliver(Figure man, Building workshop)
        {
            if (!workshop.InUse || BuildingCatalog.MaterialOf(workshop.Type) != man.Resource) return;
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
            else if (man.Action == ToGranary && to.Type == BuildingCatalog.Granary)
            {
                int fits = Math.Min(to.GranarySpace, man.Amount);
                to.GranarySpace -= fits;
                to.AddToGranary(man.Resource, fits);
                man.Amount -= fits;
                Stored?.Invoke(man.Resource, to.GranaryStock(man.Resource));
            }
            else if (man.Action == ToYard && to.Type == BuildingCatalog.StorageYard)
            {
                man.Amount -= storage.Add(to, man.Resource, man.Amount);
                Stored?.Invoke(man.Resource, storage.StockOf(to, man.Resource));
            }
        }
    }
}
