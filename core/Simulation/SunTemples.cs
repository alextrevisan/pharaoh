using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the sun temple of the city. While the obelisk is carved, peasants clear the yard. Then come the vestibule,
    /// the wall around, the gardens and, at last, the temple before the gate: for each piece of these a peasant clears the
    /// ground, a mason goes there, and a sled brings him the sandstone.
    /// </summary>
    internal class SunTemples(CityScene scene, Walking walking, Storage storage, Sleds sleds)
    {
        // Of the masons and the carpenters. The part they work on is their target.
        private const FigureAction Going = (FigureAction)9, Carving = (FigureAction)10;
        private const FigureAction Crossing = (FigureAction)7, Expecting = (FigureAction)10, Laying = (FigureAction)11, Leaving = (FigureAction)15;
        private const int StepsOfWork = 50, PartsInARow = 4;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last stone of a temple is in place.</summary>
        public event Action? Finished;

        /// <summary>The obelisks, each one standing for its temple.</summary>
        public IEnumerable<Building> All => _city.Buildings().Where(b => b is { Type: SunTemple.Type, Level: 0 });
        /// <summary>The one that still needs work. There is never another.</summary>
        public Building? UnderWay => All.Where(b => !IsDone(b)).Select(b => (Building?)b).FirstOrDefault();

        public static bool IsDone(Building temple) => (temple.TempleWorks & TempleWorks.Foretemple) != 0;

        /// <summary>The scenario asks for one more than there are.</summary>
        public bool CanBuild => All.Count() < _city.Scenario.Monuments.Count(monument => monument == SunTemple.Number);
        public bool HasSandstone => storage.StockOf(BuildingCatalog.Sandstone) >= SunTemple.Sandstone;

        /// <summary>The obelisk of the temple that a part belongs to. The parts have numbers in a row.</summary>
        public Building TempleOf(Building part) => _city.Building(part.Id - part.Level);
        private Building[] PartsOf(Building temple) => Enumerable.Range(temple.Id, SunTemple.Parts.Count).Select(_city.Building).ToArray();
        private static TemplePart KindOf(Building part) => SunTemple.Parts[part.Level].Kind;

        /// <summary>From 0 to 100.</summary>
        public int ProgressOf(Building temple) => PartsOf(temple).Sum(part => part.TempleStage) * 100 / SunTemple.AllStages;

        /// <summary>Makes the parts of one that was just put on the map. Its sandstone leaves the storage yards.</summary>
        public void Build(IReadOnlyCollection<(int X, int Y)> cells)
        {
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road)) == Terrain.Building && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != SunTemple.Parts.Sum(part => part.Size * part.Size)) return;
            var (west, north) = (ground.Min(at => at.X) + SunTemple.Handle.X, ground.Min(at => at.Y) + SunTemple.Handle.Y);
            int place = _city.Scenario.Monuments.Select((monument, i) => (Monument: monument, Place: i)).Where(each => each.Monument == SunTemple.Number)
                .Select(each => each.Place).ElementAtOrDefault(All.Count());

            if (_city.NewBuildings(SunTemple.Parts.Count) is not { } parts) return;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var (_, x, y, size) = SunTemple.Parts[i];
                part.Create(SunTemple.Type, west + x, north + y, size, scene.Map);
                part.StartTemple(i, place);
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) _city.SetBuildingAt(at.X, at.Y, part.Id);
            }
            ShowObelisk(parts[0]);
            int left = SunTemple.Sandstone;
            foreach (var yard in Yards()) left -= storage.Take(yard, BuildingCatalog.Sandstone, left);
        }

        /// <summary>All the parts go together. One that nobody has worked on yet gives the sandstone back.</summary>
        public void Remove(Building part)
        {
            var temple = TempleOf(part);
            var parts  = PartsOf(temple);
            bool isUntouched = parts.All(each => each.TempleStage == 0);
            foreach (var each in parts) scene.Remove(each);
            if (!isUntouched) return;
            int left = SunTemple.Sandstone;
            foreach (var yard in Yards()) left -= storage.Add(yard, BuildingCatalog.Sandstone, left);
        }

        private Building[] Yards() => _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();

        // ---- What there is to do.

        /// <summary>The ground of the part needs a peasant now.</summary>
        private static bool NeedsPeasant(Building part, TempleWorks works) => SunTemple.IsYard(KindOf(part))
            ? part.TempleStage == 0 || part.TempleStage == 1 && Has(works, TempleWorks.ClearedYard | TempleWorks.Obelisk)
            : part.TempleStage == 0 && CanStart(part, works);

        /// <summary>The part needs a mason now, and sandstone.</summary>
        private static bool NeedsMason(Building part, TempleWorks works) => !SunTemple.IsYard(KindOf(part))
            && part.TempleStage > 0 && part.TempleStage < SunTemple.LastStage(KindOf(part)) && CanStart(part, works);

        private static bool CanStart(Building part, TempleWorks works) => KindOf(part) switch
        {
            TemplePart.Obelisk    => false, // it has its own tasks
            TemplePart.Vestibule  => Has(works, TempleWorks.Obelisk),
            TemplePart.Foretemple => Has(works, TempleWorks.Walls | TempleWorks.Yard),
            _                     => Has(works, TempleWorks.Vestibule),
        };
        private static bool Has(TempleWorks works, TempleWorks needed) => (works & needed) == needed;

        private Building? NextFor(Building temple, Func<Building, TempleWorks, bool> isNeeded, IEnumerable<Figure> workers)
        {
            var taken = workers.Select(f => f.Target).ToHashSet();
            var works = temple.TempleWorks;
            return PartsOf(temple).Where(part => isNeeded(part, works) && !taken.Contains(part.Id)).Select(part => (Building?)part).FirstOrDefault();
        }

        private IEnumerable<Figure> PeasantsOf(Building temple) => _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == temple.Id);
        private IEnumerable<Figure> ClearersOf(Building temple) => PeasantsOf(temple).Where(f => f.Action is Monuments.ToSite or Monuments.Crossing or Monuments.Leveling);
        private IEnumerable<Figure> MasonsOf(Building temple) =>
            _city.Figures().Where(f => f.Type == Monuments.Stonemason && f.Target > temple.Id && f.Target < temple.Id + SunTemple.Parts.Count && f.Action is Going or Crossing or Expecting or Laying);

        /// <summary>Someone waits for a load of sandstone.</summary>
        public bool WaitsForSandstone(Building temple) => MasonsOf(temple).Any(f => f.Action == Expecting);

        private bool IsAtObelisk(Building temple, int figure) => _city.Figures().Any(f => f.Type == figure && f.Target == temple.Id && f.Action is Going or Carving);
        /// <summary>The obelisk is not ready, and its next task is for this guild.</summary>
        public static bool IsObeliskFor(Building temple, int figure) =>
            !Has(temple.TempleWorks, TempleWorks.Obelisk) && SunTemple.IsForCarpenter(temple.TempleStage) == (figure == Monuments.Carpenter);

        /// <summary>The road by the temple that goes the farthest.</summary>
        private (int X, int Y)? RoadTo(Building temple)
        {
            var networks = Paths.RoadNetworks(scene.Map);
            return PartsOf(temple).Select(part => Paths.RoadBeside(scene.Map, part.X, part.Y, part.Size, networks)).Where(road => road != null)
                    .OrderByDescending(road => networks[road!.Value.X, road.Value.Y]).FirstOrDefault()
                ?? PartsOf(temple).Select(part => Paths.RoadNear(scene.Map, part.X, part.Y, part.Size)).FirstOrDefault(road => road != null);
        }

        // ---- Peasants.

        /// <summary>A camp has a peasant to spare, who goes for sandstone if a mason waits for it, or works on the ground.</summary>
        public void SendPeasant(Building camp)
        {
            if (UnderWay is not { } temple || RoadTo(temple) is not { } road) return;
            int coming = PeasantsOf(temple).Count(f => f.Action is Monuments.ToYard or Monuments.Hauling or Monuments.Unloading);
            if (coming < MasonsOf(temple).Count(f => f.Action == Expecting) && sleds.YardFor(road, BuildingCatalog.Sandstone) is { } yard)
            {
                if (sleds.Send(Farming.Peasant, camp, yard.Road, yard.Id, Monuments.ToYard, Farming.PeasantImage) is { } leader)
                    (leader.Home, leader.Resource) = (temple.Id, BuildingCatalog.Sandstone);
            }
            else if (NextFor(temple, NeedsPeasant, ClearersOf(temple)) is { } part
                && sleds.Send(Farming.Peasant, camp, road, part.Id, Monuments.ToSite, Farming.PeasantImage) is { } peasant) peasant.Home = temple.Id;
        }

        public bool HasPeasant(Figure peasant) => _city.Building(peasant.Home) is { InUse: true, Type: SunTemple.Type };

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var temple = _city.Building(peasant.Home);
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
                    if (NeedsPeasant(_city.Building(peasant.Target), temple.TempleWorks)) Advance(_city.Building(peasant.Target), temple);
                    if (++peasant.CellsLeveled < PartsInARow && !isNeededInFarms() && NextFor(temple, NeedsPeasant, ClearersOf(temple)) is { } next)
                    {
                        peasant.Target = next.Id;
                        Sleds.GoAcross(peasant, (next.X, next.Y), Monuments.Crossing);
                    }
                    else GoOut(peasant, temple, Monuments.Leaving);
                    break;
                case Monuments.Leaving:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.ToYard:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (RoadTo(temple) is not { } road || !sleds.Load(peasant, road, BuildingCatalog.Sandstone)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Hauling:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else BringToMason(peasant, temple);
                    break;
                case Monuments.Unloading:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else if (MasonsOf(temple).Where(f => f.Action == Expecting && f.Target == peasant.Target).Select(f => (Figure?)f).FirstOrDefault() is { } mason)
                    {
                        (mason.Action, mason.Wait, mason.Frame) = (Laying, StepsOfWork, 0);
                        _city.DeleteFigure(peasant);
                    }
                    else BringToMason(peasant, temple);
                    break;
                default: _city.DeleteFigure(peasant); break;
            }
        }

        /// <summary>Goes to a mason that nobody else brings sandstone to, or waits for one if there will be any.</summary>
        private void BringToMason(Figure leader, Building temple)
        {
            var served = PeasantsOf(temple).Where(f => f.Action == Monuments.Unloading && f.Id != leader.Id).Select(f => f.Target).ToHashSet();
            var works  = temple.TempleWorks;
            if (MasonsOf(temple).Where(f => f.Action == Expecting && !served.Contains(f.Target)).Select(f => (int?)f.Target).Min() is { } part)
            {
                leader.Target = part;
                Sleds.GoAcross(leader, At(part), Monuments.Unloading);
            }
            else if (!PartsOf(temple).Any(each => NeedsMason(each, works))) _city.DeleteFigure(leader);
        }

        private (int X, int Y) At(int part) => (_city.Building(part).X, _city.Building(part).Y);

        private void GoOut(Figure figure, Building temple, FigureAction action)
        {
            if (RoadTo(temple) is { } road) Sleds.GoAcross(figure, road, action);
            else _city.DeleteFigure(figure);
        }

        // ---- Masons and carpenters.

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        public bool Send(Building guild, int type, int image)
        {
            if (UnderWay is not { } temple) return false;
            int? target = IsObeliskFor(temple, type) ? IsAtObelisk(temple, type) ? null : temple.Id
                : type == Monuments.Stonemason ? NextFor(temple, NeedsMason, MasonsOf(temple))?.Id : null;
            return target is { } part && RoadTo(temple) is { } road && sleds.Send(type, guild, road, part, Going, image) != null;
        }

        public bool Employs(Figure figure) => _city.Building(figure.Target) is { InUse: true, Type: SunTemple.Type };

        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        public bool Move(Figure figure, int walkingImage)
        {
            var part = _city.Building(figure.Target);
            return part.Level == 0 ? Carve(figure, part, walkingImage) : Lay(figure, part, walkingImage);
        }

        private bool Carve(Figure figure, Building temple, int walkingImage)
        {
            if (figure.Action == Going)
            {
                if (walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else (figure.Action, figure.Wait, figure.Frame) = (Carving, 0, 0);
                return true;
            }
            if (figure.Action != Carving) return false;
            if (figure.Wait > 0 && --figure.Wait == 0) Advance(temple, temple);
            if (figure.Wait > 0) return true;

            figure.IsHidden = IsObeliskFor(temple, figure.Type) && WorkerOf(temple) == null; // the scaffold shows him
            if (figure.IsHidden) figure.Wait = SunTemple.TimeFor(temple.TempleStage);
            return figure.IsHidden;
        }

        private bool Lay(Figure mason, Building part, int walkingImage)
        {
            var temple = TempleOf(part);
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
                    return true;
                case Laying:
                    Walking.Animate(mason, Monuments.CarvingImage, Monuments.CarvingFrames);
                    if (--mason.Wait > 0) return true;
                    if (NeedsMason(part, temple.TempleWorks)) Advance(part, temple);
                    // The one that is there stays for the next stone.
                    if (NeedsMason(part, temple.TempleWorks)) mason.Action = Expecting;
                    else if (NextFor(temple, NeedsMason, MasonsOf(temple)) is { } next)
                    {
                        mason.Target = next.Id;
                        Sleds.GoAcross(mason, (next.X, next.Y), Crossing);
                    }
                    else GoOut(mason, temple, Leaving);
                    return true;
                case Leaving:
                    if (!walking.Approach(mason)) return false;
                    Walking.Animate(mason, walkingImage);
                    return true;
                default: return false;
            }
        }

        // ---- The parts.

        private void Advance(Building part, Building temple)
        {
            part.TempleStage++;
            if (part.Level == 0) ShowObelisk(part);
            else if (part.TempleStage == SunTemple.LastStage(KindOf(part)))
            {
                var image  = SunTemple.ImageOf(KindOf(part));
                var ground = SunTemple.IsYard(KindOf(part)) ? Terrain.OpenSite : 0;
                foreach (var at in CityScene.SquareFrom(part))
                    scene.SetCell(at, new CityCell(scene.Map.NumberOf(image), CityMap.EdgeOf(at.X - part.X, at.Y - part.Y, part.Size), Terrain.Building | ground));
            }
            else if (part.TempleStage == 1)
                foreach (var at in CityScene.SquareFrom(part))
                    scene.SetCell(at, new CityCell(scene.Map.NumberOf(MonumentPlan.Dirt(scene.Map.RandomAt(at.X, at.Y))), CityMap.SingleCell, Terrain.Building | Terrain.OpenSite));

            var parts = PartsOf(temple);
            if (Are(kind => kind == TemplePart.Obelisk)) temple.TempleWorks |= TempleWorks.Obelisk;
            if (parts.Where(each => SunTemple.IsYard(KindOf(each))).All(each => each.TempleStage > 0)) temple.TempleWorks |= TempleWorks.ClearedYard;
            if (Are(kind => kind == TemplePart.Vestibule)) temple.TempleWorks |= TempleWorks.Vestibule;
            if (Are(SunTemple.IsWall)) temple.TempleWorks |= TempleWorks.Walls;
            if (Are(SunTemple.IsYard)) temple.TempleWorks |= TempleWorks.Yard;
            if (!IsDone(temple) && Are(kind => kind == TemplePart.Foretemple))
            {
                temple.TempleWorks |= TempleWorks.Foretemple;
                Finished?.Invoke();
            }

            bool Are(Func<TemplePart, bool> which) => parts.Where(each => which(KindOf(each))).All(each => each.TempleStage >= SunTemple.LastStage(KindOf(each)));
        }

        private void ShowObelisk(Building temple)
        {
            scene.Map.ShowSite(temple.MonumentSize, SunTemple.FileAt(temple.TempleStage));
            scene.Show(temple, GameImage.OfSite(temple.MonumentSize));
        }

        private Figure? WorkerOf(Building temple) => _city.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == temple.Id
            && f.Action == Carving && f.Wait > 0).Select(f => (Figure?)f).FirstOrDefault();

        /// <summary>The one on the scaffold, seen from the cell on the left of the obelisk.</summary>
        public ScaffoldWorker? OnScaffold()
        {
            if (UnderWay is not { } temple || Has(temple.TempleWorks, TempleWorks.Obelisk) || WorkerOf(temple) is not { } figure) return null;
            int stage = temple.TempleStage, step = SunTemple.TimeFor(stage) - figure.Wait;
            return ScaffoldWorker.At(temple, figure, SunTemple.PlaceIn(stage, step), SunTemple.SideOf(stage), step);
        }
    }

    /// <summary>Someone on the scaffold of an obelisk, in pixels from the corner of a cell.</summary>
    internal readonly record struct ScaffoldWorker(Figure Figure, (int X, int Y) Cell, int Image, int X, int Y)
    {
        /// <param name="workSide">The side to look to while he is not on his way to another place.</param>
        public static ScaffoldWorker At(Building obelisk, Figure figure, (int X, int Y, int? Side) place, int workSide, int step)
        {
            var (walk, work, frames) = figure.Type == Monuments.Carpenter
                ? (Monuments.CarpenterImage, Monuments.BuildingImage, Monuments.BuildingFrames) : (Monuments.StonemasonImage, Monuments.CarvingImage, Monuments.CarvingFrames);
            int image = place.Side is { } way ? walk + way + Paths.Directions.Length * (step % Walking.Frames) : work + workSide + Paths.Directions.Length * (step % frames);
            return new ScaffoldWorker(figure, (obelisk.X, obelisk.Y + obelisk.Size - 1), image, place.X, place.Y);
        }
    }
}
