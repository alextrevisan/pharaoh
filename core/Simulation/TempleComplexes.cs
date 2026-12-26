using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The temple complex of the city: its three halls, which are buildings chained to the first one, and what is added to it.</summary>
    internal class TempleComplexes(CityScene scene)
    {
        private readonly SavedCity _city = scene.City;

        /// <summary>The first hall, which stands for the whole. There is never another complex.</summary>
        public Building? Whole => _city.Buildings().Where(b => TempleComplex.Has(b.Type) && b.Previous == 0).Select(b => (Building?)b).FirstOrDefault();

        /// <summary>There is no complex yet, or it still has no such upgrade. Other buildings do not matter.</summary>
        public bool Allows(int type) => TempleComplex.Has(type) ? Whole == null
            : !TempleComplex.IsUpgrade(type) || Whole is { } complex && (complex.Altars & TempleComplex.FlagOf(type)) == 0;

        /// <summary>Makes the halls of a complex that was just put on the map.</summary>
        public void Build((int X, int Y, int God, bool IsStanding) complex)
        {
            if (_city.NewBuildings(TempleComplex.Halls) is not { } halls) return;
            for (int i = 0; i < halls.Length; i++)
            {
                var hall   = halls[i];
                var (x, y) = TempleComplex.HallAt(i, complex.IsStanding);
                hall.Create(BuildingCatalog.FirstComplex + complex.God, complex.X + x, complex.Y + y, TempleComplex.HallSize, scene.Map);
                hall.Level = complex.IsStanding ? TempleComplex.Halls + i : i;
                hall.Side  = complex.IsStanding ? TempleComplex.Standing : 0;
                if (i > 0) (hall.Previous, halls[i - 1].Next) = (halls[i - 1].Id, hall.Id);
            }
            _city.NoteComplex(halls[0]);
            // The yard belongs to the first hall.
            foreach (var at in CellsOf(halls[0])) _city.SetBuildingAt(at.X, at.Y, halls[0].Id);
            foreach (var hall in halls)
                foreach (var at in CityScene.SquareFrom(hall)) _city.SetBuildingAt(at.X, at.Y, hall.Id);
        }

        /// <summary>Takes note of the altar and the oracle that are on the map.</summary>
        public void Look()
        {
            if (Whole is { } whole && TempleComplex.Find(scene.Map, whole.X, whole.Y) is { } complex && complex.IsStanding == (whole.Side == TempleComplex.Standing)) whole.Altars = TempleComplex.UpgradesOf(scene.Map, complex);
        }

        public Building FirstOf(Building hall)
        {
            for (int i = 0; i < TempleComplex.Halls && hall.Previous != 0; i++) hall = _city.Building(hall.Previous);
            return hall;
        }

        /// <summary>All the cells of the complex, given its first hall.</summary>
        public static (int X, int Y)[] CellsOf(Building first) =>
            TempleComplex.CellsOf(first.Side == TempleComplex.Standing).Select(cell => (first.X + cell.X, first.Y + cell.Y)).ToArray();

        /// <summary>The halls go together, with their yard.</summary>
        public void Remove(Building hall)
        {
            var first = FirstOf(hall);
            var halls = new List<Building> { first };
            while (halls.Count < TempleComplex.Halls && halls[^1].Next is > 0 and var next) halls.Add(_city.Building(next));
            foreach (var (x, y) in CellsOf(first))
                if (scene.Map.Contains(x, y) && halls.Any(each => each.Id == _city.BuildingAt(x, y))) _city.SetBuildingAt(x, y, 0);
            foreach (var each in halls) each.Delete();
            _city.NoteComplex(null);
        }
    }
}
