using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on a monument of sandstone that is made of many parts: a sun temple or a mausoleum. The first part stands for
    /// the whole, and the others have the numbers after its own. Peasants clear the ground of the parts, a mason goes to each one
    /// that needs stone, and a sled brings it to him.
    /// </summary>
    internal abstract class SandstoneWorks(CityScene scene, Walking walking, Storage storage, Sleds sleds) : IMonumentWorks
    {
        // Of the masons and the carpenters. The part they work on is their target.
        protected const FigureAction Going = (FigureAction)9;
        protected const FigureAction Crossing = (FigureAction)7, Expecting = (FigureAction)10, Laying = (FigureAction)11, Leaving = (FigureAction)15;
        protected const int StepsOfWork = 50;
        private const int PartsInARow = 4;

        protected readonly SavedCity City = scene.City;
        protected CityScene Scene => scene;
        protected Walking Walking => walking;

        /// <summary>The last stone of one is in place.</summary>
        public event Action<string>? Finished;
        protected void Finish(string monument) => Finished?.Invoke(monument);

        // ---- What each kind is.

        protected abstract int Type { get; }
        protected abstract int PartCount { get; }
        /// <summary>The sandstone that it takes from the storage yards to begin.</summary>
        protected abstract int Sandstone { get; }
        /// <summary>What it is worth for the rating of the monuments.</summary>
        public abstract int Points { get; }
        /// <summary>The number that scenarios ask for it with.</summary>
        public abstract int NumberOf(Building whole);
        public int PointsOf(Building whole) => Points;
        public virtual bool Has(int type) => type == Type;
        public abstract bool CanBuild(int type);
        public abstract bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells);

        public abstract bool IsDone(Building whole);
        /// <summary>From 0 to 100.</summary>
        public abstract int ProgressOf(Building whole);
        /// <summary>The loads that masons still wait for, one after another.</summary>
        protected abstract int LoadsLeft(Building whole);
        /// <summary>All the loads that masons lay in one.</summary>
        protected abstract int Loads { get; }
        /// <summary>The foreman of some counts those that left the storage yards at the beginning too.</summary>
        protected virtual int LoadsTold => 0;
        public MonumentAccount AccountOf(Building whole) => new(NumberOf(whole), ProgressOf(whole), [(BuildingCatalog.Sandstone, LoadsLeft(whole))])
        {
            Total = [(BuildingCatalog.Sandstone, Loads + LoadsTold)],
        };
        /// <summary>The ground of the part needs a peasant now.</summary>
        protected abstract bool NeedsPeasant(Building part, Building whole);
        /// <summary>The part needs a mason now, and sandstone.</summary>
        protected abstract bool NeedsMason(Building part, Building whole);
        /// <summary>A peasant finished his work on the part.</summary>
        protected abstract void Clear(Building part, Building whole);
        /// <summary>A mason laid his stone there.</summary>
        protected abstract void LayStone(Building part, Building whole);

        // ---- The buildings.

        /// <summary>The first part of each one, which stands for the whole.</summary>
        public IEnumerable<Building> All => City.Buildings().Where(b => b.Type == Type && b.Level == 0 && !b.IsInherited);
        /// <summary>The one that still needs work. There is never another.</summary>
        public Building? UnderWay => All.Where(b => !IsDone(b)).FirstOrNull();
        public bool HasSandstone => storage.StockFor(StoreUsers.Monuments, BuildingCatalog.Sandstone) >= Sandstone;

        /// <summary>The first part of the one that a part belongs to.</summary>
        public Building WholeOf(Building part) => City.Building(part.Id - part.Level);
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => scene.CellsOfWhole(part);
        protected Building[] PartsOf(Building whole) => Enumerable.Range(whole.Id, PartCount).Select(City.Building).ToArray();

        /// <summary>
        /// Makes the parts of one that was just put on the map, given their places from the cell in the north corner of its
        /// ground. Its sandstone leaves the storage yards. Null if the cells are not those of a new one.
        /// </summary>
        protected Building[]? Create(IReadOnlyCollection<(int X, int Y)> cells, IReadOnlyList<(int X, int Y, int Size)> places, int number)
        {
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road)) == Terrain.Building && City.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != places.Sum(part => part.Size * part.Size)) return null;
            var (west, north) = (ground.Min(at => at.X), ground.Min(at => at.Y));
            int place = City.Scenario.Monuments.Select((monument, i) => (Monument: monument, Place: i)).Where(each => each.Monument == number)
                .Select(each => each.Place).ElementAtOrDefault(All.Count());

            if (City.NewBuildings(places.Count) is not { } parts) return null;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var (x, y, size) = places[i];
                part.Create(Type, west + x, north + y, size, scene.Map);
                part.StartInSite(i, place);
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) City.SetBuildingAt(at.X, at.Y, part.Id);
            }
            storage.TakeFromYards(StoreUsers.Monuments, BuildingCatalog.Sandstone, Sandstone);
            return parts;
        }

        /// <summary>All the parts go together. One that nobody has worked on yet gives the sandstone back.</summary>
        public void Remove(Building part)
        {
            var parts = PartsOf(WholeOf(part));
            bool isUntouched = parts.All(each => each.PartStage == 0);
            foreach (var each in parts) scene.Remove(each);
            if (!isUntouched) return;
            int left = Sandstone;
            foreach (var yard in Yards()) left -= storage.Add(yard, BuildingCatalog.Sandstone, left);
        }

        private Building[] Yards() => City.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();

        /// <summary>The ground of the part is bare from now on.</summary>
        protected void ShowCleared(Building part)
        {
            foreach (var at in CityScene.SquareFrom(part))
                scene.SetCell(at, new CityCell(scene.Map.NumberOf(MonumentPlan.Dirt(scene.Map.RandomAt(at.X, at.Y))), CityMap.SingleCell, Terrain.Building | Terrain.OpenSite));
        }

        /// <param name="isGround">People may still walk over it.</param>
        protected void ShowReady(Building part, GameImage image, bool isGround)
        {
            foreach (var at in CityScene.SquareFrom(part))
                scene.SetCell(at, new CityCell(scene.Map.NumberOf(image), CityMap.EdgeOf(at.X - part.X, at.Y - part.Y, part.Size), Terrain.Building | (isGround ? Terrain.OpenSite : 0)));
        }

        // ---- What there is to do.

        protected Building? NextFor(Building whole, Func<Building, Building, bool> isNeeded, IEnumerable<Figure> workers)
        {
            var taken = workers.Select(f => f.Target).ToHashSet();
            return PartsOf(whole).Where(part => isNeeded(part, whole) && !taken.Contains(part.Id)).FirstOrNull();
        }

        private IEnumerable<Figure> PeasantsOf(Building whole) => City.Figures().Where(f => f.Type == Farming.Peasant && f.Home == whole.Id);
        private IEnumerable<Figure> ClearersOf(Building whole) => PeasantsOf(whole).Where(f => f.Action is Monuments.ToSite or Monuments.Crossing or Monuments.Leveling);
        protected IEnumerable<Figure> MasonsOf(Building whole) => WorkersOf(whole, Monuments.Stonemason);
        protected IEnumerable<Figure> WorkersOf(Building whole, int type) =>
            City.Figures().Where(f => f.Type == type && f.Target > whole.Id && f.Target < whole.Id + PartCount && f.Action is Going or Crossing or Expecting or Laying);

        /// <summary>Someone waits for a load of sandstone.</summary>
        public bool WaitsForSandstone(Building whole) => MasonsOf(whole).Any(f => f.Action == Expecting);

        /// <summary>The road by it that goes the farthest.</summary>
        protected (int X, int Y)? RoadTo(Building whole)
        {
            var networks = Paths.RoadNetworks(scene.Map);
            return PartsOf(whole).Select(part => Paths.RoadBeside(scene.Map, part.X, part.Y, part.Size, networks)).Where(road => road != null)
                    .OrderByDescending(road => networks[road!.Value.X, road.Value.Y]).FirstOrDefault()
                ?? PartsOf(whole).Select(part => Paths.RoadNear(scene.Map, part.X, part.Y, part.Size)).FirstOrDefault(road => road != null);
        }

        // ---- Peasants.

        /// <summary>A camp has a peasant to spare, who goes for sandstone if a mason waits for it, or works on the ground. False if there is nothing to do.</summary>
        public bool SendPeasant(Building camp)
        {
            if (UnderWay is not { } whole || RoadTo(whole) is not { } road) return false;
            int coming = PeasantsOf(whole).Count(f => f.Action is Monuments.ToYard or Monuments.Hauling or Monuments.Unloading);
            if (coming < MasonsOf(whole).Count(f => f.Action == Expecting) && sleds.YardFor(road, BuildingCatalog.Sandstone) is { } yard)
            {
                if (sleds.Send(Farming.Peasant, camp, yard.Road, yard.Id, Monuments.ToYard, Farming.PeasantImage) is not { } leader) return false;
                (leader.Home, leader.Resource) = (whole.Id, BuildingCatalog.Sandstone);
                return true;
            }
            if (NextFor(whole, NeedsPeasant, ClearersOf(whole)) is not { } part
                || sleds.Send(Farming.Peasant, camp, road, part.Id, Monuments.ToSite, Farming.PeasantImage) is not { } peasant) return false;
            peasant.Home = whole.Id;
            return true;
        }

        public bool HasPeasant(Figure peasant) => City.Building(peasant.Home) is { InUse: true } home && home.Type == Type;

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var whole = City.Building(peasant.Home);
            switch (peasant.Action)
            {
                case Monuments.ToSite:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else Sleds.GoAcross(peasant, At(peasant.Target), Monuments.Crossing);
                    break;
                case Monuments.Crossing:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else (peasant.Action, peasant.Wait, peasant.Frame) = (Monuments.Leveling, StepsOfWork, 0);
                    break;
                case Monuments.Leveling:
                    Walking.Animate(peasant, Monuments.LevelingImage, Monuments.LevelingFrames);
                    if (--peasant.Wait > 0) break;
                    if (NeedsPeasant(City.Building(peasant.Target), whole)) Clear(City.Building(peasant.Target), whole);
                    if (++peasant.CellsLeveled < PartsInARow && !isNeededInFarms() && NextFor(whole, NeedsPeasant, ClearersOf(whole)) is { } next)
                    {
                        peasant.Target = next.Id;
                        Sleds.GoAcross(peasant, (next.X, next.Y), Monuments.Crossing);
                    }
                    else GoOut(peasant, whole, Monuments.Leaving);
                    break;
                case Monuments.Leaving:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.ToYard:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (RoadTo(whole) is not { } road || !sleds.Load(peasant, road, BuildingCatalog.Sandstone)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Hauling:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else BringToMason(peasant, whole);
                    break;
                case Monuments.Unloading:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else if (MasonsOf(whole).Where(f => f.Action == Expecting && f.Target == peasant.Target).FirstOrNull() is { } mason)
                    {
                        (mason.Action, mason.Wait, mason.Frame) = (Laying, StepsOfWork, 0);
                        City.DeleteFigure(peasant);
                    }
                    else BringToMason(peasant, whole);
                    break;
                default: City.DeleteFigure(peasant); break;
            }
        }

        /// <summary>Goes to a mason that nobody else brings sandstone to, or waits for one if there will be any.</summary>
        private void BringToMason(Figure leader, Building whole)
        {
            var served = PeasantsOf(whole).Where(f => f.Action == Monuments.Unloading && f.Id != leader.Id).Select(f => f.Target).ToHashSet();
            if (MasonsOf(whole).Where(f => f.Action == Expecting && !served.Contains(f.Target)).Select(f => (int?)f.Target).Min() is { } part)
            {
                leader.Target = part;
                Sleds.GoAcross(leader, At(part), Monuments.Unloading);
            }
            else if (!PartsOf(whole).Any(each => NeedsMason(each, whole))) City.DeleteFigure(leader);
        }

        private (int X, int Y) At(int part) => (City.Building(part).X, City.Building(part).Y);

        protected void GoOut(Figure figure, Building whole, FigureAction action)
        {
            if (RoadTo(whole) is { } road) Sleds.GoAcross(figure, road, action);
            else City.DeleteFigure(figure);
        }

        // ---- Masons and carpenters.

        /// <summary>The part that someone from this guild has to go to now, or null.</summary>
        protected abstract int? TargetFor(Building whole, int figure);

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        public bool Send(Building guild, int type, int image) => UnderWay is { } whole && TargetFor(whole, type) is { } part
            && RoadTo(whole) is { } road && sleds.Send(type, guild, road, part, Going, image) != null;

        public bool Employs(Figure figure) => City.Building(figure.Target) is { InUse: true } target && target.Type == Type;

        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        public abstract bool Move(Figure figure, int walkingImage);

        /// <summary>One step of a mason. False if he has to go back to the guild.</summary>
        protected bool Lay(Figure mason, Building part, int walkingImage)
        {
            var whole = WholeOf(part);
            switch (mason.Action)
            {
                case Going:
                    if (walking.Walk(mason)) Walking.Animate(mason, walkingImage);
                    else Sleds.GoAcross(mason, (part.X, part.Y), Crossing);
                    return true;
                case Crossing:
                    if (walking.Approach(mason)) Walking.Animate(mason, walkingImage);
                    else mason.Action = Expecting;
                    return true;
                case Expecting:
                    Walking.Animate(mason, Monuments.WaitingMasonImage, 1);
                    // Nothing comes for a stone that cannot be laid any more.
                    if (!NeedsMason(part, whole)) GoOut(mason, whole, Leaving);
                    return true;
                case Laying:
                    Walking.Animate(mason, Monuments.CarvingImage, Monuments.CarvingFrames);
                    if (--mason.Wait > 0) return true;
                    if (NeedsMason(part, whole)) LayStone(part, whole);
                    // The one that is there stays for the next stone.
                    if (NeedsMason(part, whole)) mason.Action = Expecting;
                    else if (NextFor(whole, NeedsMason, MasonsOf(whole)) is { } next)
                    {
                        mason.Target = next.Id;
                        Sleds.GoAcross(mason, (next.X, next.Y), Crossing);
                    }
                    else GoOut(mason, whole, Leaving);
                    return true;
                case Leaving:
                    if (!walking.Approach(mason)) return false;
                    Walking.Animate(mason, walkingImage);
                    return true;
                default: return false;
            }
        }
    }
}
