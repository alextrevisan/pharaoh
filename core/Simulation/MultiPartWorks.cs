using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on a kind of monument that is made of many buildings. The first part stands for the whole, and the others have
    /// the numbers after its own.
    /// </summary>
    internal abstract class MultiPartWorks(CityScene scene, Walking walking) : IMonumentWorks
    {
        protected readonly SavedCity City = scene.City;
        protected CityScene Scene => scene;
        protected Walking Walking => walking;

        public event Action<string>? Finished;
        /// <summary>The last piece of work on one is done.</summary>
        protected void Finish(string monument) => Finished?.Invoke(monument);

        public abstract IEnumerable<Building> All { get; }
        public abstract int NumberOf(Building whole);
        public abstract int PointsOf(Building whole);
        public abstract int ProgressOf(Building whole);
        public abstract bool Has(int type);
        public abstract bool CanBuild(int type);
        public abstract bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells);

        // The defaults of the interface cannot be overridden from a class that comes from this one.
        public virtual bool SendPeasant(Building camp) => false;
        public virtual bool HasPeasant(Figure peasant) => false;
        public virtual void MovePeasant(Figure peasant, Func<bool> isNeededInFarms) { }

        public abstract bool Send(Building guild, int type, int image);
        public abstract bool Employs(Figure figure);
        public abstract bool Move(Figure figure, int walkingImage);

        // ---- The parts.

        protected abstract int CountOf(Building whole);
        /// <summary>The first part of the one that a part belongs to.</summary>
        public virtual Building WholeOf(Building part) => City.Building(part.Id - part.Level);
        public virtual Building[] PartsOf(Building whole) => Enumerable.Range(whole.Id, CountOf(whole)).Select(City.Building).ToArray();
        public virtual IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => scene.CellsOfWhole(part);

        /// <summary>All the parts go together.</summary>
        public virtual void Remove(Building part)
        {
            foreach (var each in PartsOf(WholeOf(part))) scene.Remove(each);
        }

        /// <summary>The cells to build on, which have no building yet.</summary>
        /// <param name="mask">The terrain that matters.</param>
        /// <param name="mark">What there has to be of it.</param>
        protected (int X, int Y)[] GroundOf(IReadOnlyCollection<(int X, int Y)> cells, Terrain mask, Terrain mark) =>
            cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & mask) == mark && City.BuildingAt(at.X, at.Y) == 0).ToArray();

        /// <summary>The cell that the places of the parts are counted from, or null if the ground is not that of a new one.</summary>
        // The rows of cells have no gap, so that their first ones say where the monument is.
        protected static (int X, int Y)? CornerOf((int X, int Y)[] ground, IReadOnlyList<(int X, int Y, int Size)> places) =>
            ground.Length != places.Sum(part => part.Size * part.Size) ? null
            : (ground.Min(at => at.X) - places.Min(part => part.X), ground.Min(at => at.Y) - places.Min(part => part.Y));

        /// <summary>Makes the parts and puts them on the map. Null, with nothing made, if there is no room for them all.</summary>
        /// <param name="start">Writes what the kind of monument needs in a new part, given its place among them.</param>
        protected Building[]? CreateParts(int type, (int X, int Y) corner, IReadOnlyList<(int X, int Y, int Size)> places, Action<Building, int> start)
        {
            if (City.BuildingStore.New(places.Count) is not { } parts) return null;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var (x, y, size) = places[i];
                part.Create(type, corner.X + x, corner.Y + y, size, scene.Map);
                start(part, i);
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in part.Cells()) City.BuildingStore.SetAt(at.X, at.Y, part.Id);
            }
            return parts;
        }
    }
}
