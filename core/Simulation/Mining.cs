using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Gold mines, which make a little every day, and the men who take the gold to the palace to become money.</summary>
    internal class Mining(CityScene scene, Walking walking)
    {
        private const FigureAction Waiting = (FigureAction)8, ToPalace = (FigureAction)11, Returning = (FigureAction)15;
        private const int FullLoad = 200;
        private const int StepsBetweenTries = 30;

        private readonly SavedCity _city = scene.City;

        /// <summary>A load got to the palace.</summary>
        public event Action? Delivered;

        public static bool Has(Building building) => building.Type == BuildingCatalog.GoldMine;

        /// <summary>A day of work: each worker counts one. A full mine stops until its man is back.</summary>
        public void Work()
        {
            bool isHelped = TempleComplexes.HelpsMaker(_city, BuildingCatalog.GoldMine);
            foreach (var building in _city.Buildings())
            {
                if (!Has(building) || !building.HasRoad) continue;
                var mine = building;
                mine.Progress += mine.Workers + (isHelped ? mine.Workers / 2 : 0);
                if (mine.Progress < FullLoad) continue;
                if (mine.Walker != 0 || walking.Appear(Carts.Man, mine.Road, Waiting) is not { } man)
                {
                    mine.Progress = FullLoad;
                    continue;
                }
                mine.Progress -= FullLoad;
                mine.Walker    = man.Id;
                man.Building   = mine.Id;
                man.Resource   = Building.Gold;
                man.Amount     = Carts.Load;
                man.Direction  = 4;
                man.Image      = Carts.ManImage + man.Direction;
                Carts.Show(man);
            }
        }

        public void Move(Figure man)
        {
            var mine = _city.Building(man.Building);
            if (!mine.InUse || mine.Walker != man.Id)
            {
                _city.FigureStore.Delete(man);
                return;
            }
            if (man.Action == Waiting)
            {
                if (++man.Wait < StepsBetweenTries) return;
                man.Wait = 0;
                if (Palace() is not { } palace || !walking.Head(man, palace.Road, onRoads: true)) return;
                man.Target = palace.Id;
                man.Action = ToPalace;
                return;
            }
            if (walking.Walk(man))
            {
                Walking.Animate(man, Carts.ManImage);
                Carts.Show(man);
                return;
            }
            if (man.Action == ToPalace)
            {
                if (_city.Building(man.Target) is not { InUse: true } palace || !BuildingCatalog.IsPalace(palace.Type))
                {
                    man.Action = Waiting; // it was demolished on the way
                    return;
                }
                _city.Funds     += man.Amount;
                _city.GoldMined += man.Amount;
                _city.Accounts.Add(Entry.Gold, man.Amount);
                man.Amount       = 0;
                Delivered?.Invoke();
                if (walking.Head(man, mine.Road, onRoads: true))
                {
                    man.Action = Returning;
                    return;
                }
            }
            mine.Walker = 0;
            _city.FigureStore.Delete(man);
        }

        private Building? Palace()
        {
            foreach (var building in _city.Buildings().Where(b => BuildingCatalog.IsPalace(b.Type)))
                if (building is { HasRoad: true, Workers: > 0 }) return building;
            return null;
        }
    }
}
