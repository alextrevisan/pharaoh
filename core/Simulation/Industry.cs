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
        private const int StepsBetweenTries = 30;
        private const int MostMaterial = 200;

        /// <summary>The progress a load takes. Workshops use one load of material for each they make.</summary>
        public const int RawProgress = 200, WorkshopProgress = 400;

        private readonly SavedCity _city = scene.City;

        /// <summary>A resource got to a granary or a storage yard, which has this much of it now.</summary>
        public event Action<int, int>? Stored;

        /// <summary>The man belongs to a building whose loads this part moves.</summary>
        public static bool Has(Building building) =>
            BuildingCatalog.IsFarm(building.Type) || building.Type is BuildingCatalog.ClayPit or BuildingCatalog.Potter;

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
                if (maker.Progress < full || maker.Walker != 0 || !SendLoad(maker, Carts.Load)) continue;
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
            else if (!Try(ToWorkshop, b => BuildingCatalog.MaterialOf(b.Type) == resource && b.Goods < MostMaterial && !IsExpected(b)))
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

        private bool IsExpected(Building workshop) =>
            _city.Figures().Any(f => f is { Type: Carts.Man, Action: ToWorkshop } && f.Target == workshop.Id);

        private void Forget(Figure man)
        {
            var target = _city.Building(man.Target);
            if (man.Action == ToWorkshop && target.InUse) target.IsExpecting = false;
        }

        private void Unload(Figure man)
        {
            var to = _city.Building(man.Target);
            if (!to.InUse) return;
            if (man.Action == ToWorkshop && BuildingCatalog.MaterialOf(to.Type) == man.Resource)
            {
                to.IsExpecting = false;
                to.Goods      += man.Amount;
                man.Amount     = 0;
            }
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
