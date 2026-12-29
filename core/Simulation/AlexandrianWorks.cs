using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the monuments of Alexandria. Only one person works on each at a time. In every stage a mason comes, waits
    /// for the sleds that the peasants bring, and builds; some stages also need a carpenter. The ground of the Library is cleared
    /// by peasants before, each one in some of the parts.
    /// </summary>
    internal class AlexandrianWorks(CityScene scene, Walking walking, Sleds sleds) : IMonumentWorks
    {
        // The actions are those of the original.
        private const FigureAction Going = (FigureAction)9, Expecting = (FigureAction)10, Raising = (FigureAction)11, Scaffolding = (FigureAction)10,
            HaulingToPharos = (FigureAction)35, HaulingToCaesareum = (FigureAction)34, HaulingToLibrary = (FigureAction)31, GoingToClear = (FigureAction)32, Clearing = (FigureAction)33;
        private const int ClearingTime = 100, PartsPerPeasant = 4, Cleared = 2;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last stage of one is done.</summary>
        public event Action<string>? Finished;

        // ---- The buildings.

        public IEnumerable<Building> All => _city.Buildings().Where(b => b.InUse && b.Level == 0 && !b.IsInherited && AlexandrianMonument.OfType(b.Type) != null);
        public static AlexandrianMonument KindOf(Building part) => AlexandrianMonument.OfType(part.Type)!;
        public int NumberOf(Building whole) => KindOf(whole).Number;
        public int PointsOf(Building whole) => KindOf(whole).Points;
        public int ProgressOf(Building whole) => KindOf(whole).ProgressOf(whole.PartStage);
        /// <summary>The sleds that its masons still wait for, those of marble first.</summary>
        public MonumentAccount AccountOf(Building whole)
        {
            var kind = KindOf(whole);
            var left = Enumerable.Range(whole.PartStage, kind.Finished - whole.PartStage).Where(stage => kind.TaskFor(stage, false) != null && (stage > whole.PartStage || Needs(whole, Monuments.Stonemason)))
                .GroupBy(kind.MaterialAt).ToDictionary(stages => stages.Key, stages => stages.Count() * kind.Sleds);
            return new(kind.Number, ProgressOf(whole), [.. new[] { BuildingCatalog.Marble, BuildingCatalog.Granite, BuildingCatalog.Copper }.Where(left.ContainsKey).Select(material => (material, left[material]))]);
        }
        public static bool IsDone(Building whole) => whole.PartStage >= KindOf(whole).Finished;
        /// <summary>The first part of the one that a part belongs to.</summary>
        public Building WholeOf(Building part) => _city.Building(part.Id - part.Level);
        internal static int CountOf(AlexandrianMonument kind) => kind.Parts.Count + (kind.OwnsDoor ? 1 : 0);
        private Building[] PartsOf(Building whole) => Enumerable.Range(whole.Id, CountOf(KindOf(whole))).Select(_city.Building).ToArray();

        public bool Has(int type) => AlexandrianMonument.OfType(type) != null;
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => scene.CellsOfWhole(part);

        /// <summary>There is never more than one of each.</summary>
        public bool CanBuild(int type) => All.All(whole => whole.Type != type);

        /// <summary>Makes the parts of one that was just put on the map.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var kind   = AlexandrianMonument.OfType(type)!;
            var mark   = kind.FirstStage > 0 ? Terrain.OpenSite : Terrain.Building;
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.OpenSite)) == mark && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != kind.Parts.Sum(part => part.Size * part.Size)) return true;
            var (x, y) = (ground.Min(at => at.X) - kind.Parts.Min(part => part.X), ground.Min(at => at.Y) - kind.Parts.Min(part => part.Y));
            int place  = _city.Scenario.Monuments.TakeWhile(number => number != kind.Number).Count();

            if (_city.NewBuildings(CountOf(kind)) is not { } parts) return true;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var plan = i < kind.Parts.Count ? kind.Parts[i] : (kind.Door.X, kind.Door.Y, Size: 1);
                part.Create(kind.Type, x + plan.X, y + plan.Y, plan.Size, scene.Map);
                part.StartInSite(i, place);
                part.PartStage = (byte)kind.StartStage;
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) _city.SetBuildingAt(at.X, at.Y, part.Id);
            }
            scene.Map.ShowStage(kind, kind.StartStage);
            return true;
        }

        /// <summary>All the parts go together.</summary>
        public void Remove(Building part)
        {
            var whole = WholeOf(part);
            foreach (var each in Enumerable.Range(whole.Id, CountOf(KindOf(part))).Select(_city.Building).ToArray()) scene.Remove(each);
        }

        // ---- What there is to do.

        /// <summary>The cell where the workers come to, by any ground. Null if nobody can get there from outside.</summary>
        public static (int X, int Y)? RoadTo(Building whole) => whole.HasRoad ? whole.Road : null;

        /// <summary>Finds out who can be reached.</summary>
        /// <param name="distances">To each cell from where people come into the map.</param>
        public void FindDoors(int[,] distances)
        {
            foreach (var whole in All.ToArray())
            {
                var kind = KindOf(whole);
                foreach (var each in PartsOf(whole))
                {
                    var part = each;
                    var door = DoorOf(whole, part);
                    int distance = !scene.Map.Contains(door.X, door.Y) ? 0 : kind.OwnsDoor ? NextTo(door, distances) : distances[door.X, door.Y];
                    (part.EntryDistance, part.Road) = (distance, distance > 0 ? door : (0, 0));
                }
            }
        }

        /// <summary>Until all the ground is clear, people go to each part.</summary>
        private static (int X, int Y) DoorOf(Building whole, Building part)
        {
            var kind = KindOf(whole);
            return IsClearing(whole) ? (part.X + part.Size / 2, part.Y + part.Size / 2) : (whole.X - kind.Parts[0].X + kind.Door.X, whole.Y - kind.Parts[0].Y + kind.Door.Y);
        }

        // The door is a part of the monument, and nobody goes through it.
        private int NextTo((int X, int Y) door, int[,] distances) => Enumerable.Range(0, Paths.Directions.Length / 2).Select(side => Paths.Directions[side * 2])
            .Select(way => (X: door.X + way.X, Y: door.Y + way.Y)).Where(at => scene.Map.Contains(at.X, at.Y) && distances[at.X, at.Y] > 0)
            .Select(at => distances[at.X, at.Y] + 1).DefaultIfEmpty(0).Min();

        /// <summary>Peasants still have ground to clear, and nobody else can work.</summary>
        public static bool IsClearing(Building whole) => whole.PartStage < KindOf(whole).FirstStage;

        /// <summary>Someone of this trade still has something to do in this stage.</summary>
        public static bool Needs(Building whole, int figure) => TaskOf(whole, figure) != null;
        private static AlexandrianMonument.Task? TaskOf(Building whole, int figure) =>
            (whole.TradesDone & BitOf(figure)) != 0 ? null : KindOf(whole).TaskFor(whole.PartStage, figure == Monuments.Carpenter);
        private static byte BitOf(int figure) => figure == Monuments.Carpenter ? (byte)2 : (byte)1;

        /// <summary>Who works there or is on the way.</summary>
        private Figure? WorkerOf(Building whole) => _city.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == whole.Id
            && f.Action is Going or Expecting or Raising).FirstOrNull();
        private Figure? WaitingMason(Building whole) => WorkerOf(whole) is { Type: Monuments.Stonemason, Action: Expecting } mason ? mason : null;

        /// <summary>What a mason waits for, or null if none does.</summary>
        public int? MissingFor(Building whole) => WaitingMason(whole) == null ? null : KindOf(whole).MaterialAt(whole.PartStage);

        // ---- Peasants, who only haul the stone.

        public bool SendPeasant(Building camp)
        {
            foreach (var each in All.Where(whole => !IsDone(whole)).ToArray())
            {
                var whole = each;
                if (IsClearing(whole))
                {
                    if (NextToClear(whole) is not { } part || RoadTo(part) is not { } way || sleds.Send(Farming.Peasant, camp, way, part.Id, GoingToClear, Farming.PeasantImage) is not { } clearer) continue;
                    (clearer.Home, part.CliffWorker) = (whole.Id, clearer.Id);
                    return true;
                }
                if (WaitingMason(whole) is not { } mason || PeasantsOf(whole).Any() || RoadTo(whole) is not { } road) continue;
                int material = KindOf(whole).MaterialAt(whole.PartStage);
                if (sleds.YardFor(road, material) is not { } yard || sleds.Send(Farming.Peasant, camp, yard.Road, yard.Id, Monuments.ToYard, Farming.PeasantImage) is not { } peasant) continue;
                (peasant.Home, peasant.Resource, peasant.Follows, mason.Follows) = (whole.Id, (byte)material, mason.Id, peasant.Id);
                return true;
            }
            return false;
        }

        /// <summary>The first part that nobody works on or goes to.</summary>
        private Building? NextToClear(Building whole)
        {
            var taken = _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == whole.Id && f.Action is GoingToClear or Clearing).Select(f => f.Target).ToHashSet();
            return PartsOf(whole).Where(part => part.PartStage < Cleared && !taken.Contains(part.Id)).FirstOrNull();
        }

        private IEnumerable<Figure> PeasantsOf(Building whole) => _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == whole.Id && (f.Action == Monuments.ToYard || IsHauling(f)));
        private static bool IsHauling(Figure peasant) => peasant.Action is HaulingToPharos or HaulingToCaesareum or HaulingToLibrary;

        public bool HasPeasant(Figure peasant) => _city.Building(peasant.Home) is { InUse: true } home && AlexandrianMonument.OfType(home.Type) != null;

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var whole = _city.Building(peasant.Home);
            if (peasant.Action == Monuments.ToYard)
            {
                if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                else if (RoadTo(whole) is not { } road || !sleds.Load(peasant, road, peasant.Resource)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                else peasant.Action = whole.Type == AlexandrianMonument.Pharos.Type ? HaulingToPharos : whole.Type == AlexandrianMonument.Library.Type ? HaulingToLibrary : HaulingToCaesareum;
            }
            else if (peasant.Action == GoingToClear)
            {
                if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                else (peasant.Action, peasant.Wait, peasant.Frame) = (Clearing, ClearingTime, 0);
            }
            else if (peasant.Action == Clearing)
            {
                Walking.Animate(peasant, Monuments.LevelingImage, Monuments.LevelingFrames);
                if (--peasant.Wait <= 0) Clear(peasant, whole, isNeededInFarms);
            }
            else if (IsHauling(peasant) && walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
            else
            {
                if (IsHauling(peasant)) Deliver(whole);
                _city.DeleteFigure(peasant);
            }
        }

        /// <summary>The ground of a part is ready. The peasant goes on with another one, or home. The masons may come after the last one.</summary>
        private void Clear(Figure peasant, Building whole, Func<bool> isNeededInFarms)
        {
            var part = _city.Building(peasant.Target);
            part.CliffWorker = 0;
            if (part.PartStage < Cleared)
            {
                part.PartStage = Cleared;
                Show(part, whole);
            }
            if (++peasant.CellsLeveled < PartsPerPeasant && !isNeededInFarms() && NextToClear(whole) is { } next && walking.Head(peasant, DoorOf(whole, next)))
                (peasant.Action, peasant.Target, next.CliffWorker) = (GoingToClear, next.Id, peasant.Id);
            else sleds.GoHome(peasant, Monuments.PeasantGoingHome); // before the walls close the way
            if (PartsOf(whole).All(each => each.PartStage >= Cleared)) Begin(whole, KindOf(whole).FirstStage);
        }

        private static void Start(Figure mason, Building whole) => (mason.Action, mason.Wait, mason.CellsLeveled) = (Raising, TaskOf(whole, mason.Type)!.Time, 0);

        /// <summary>A sled came. The mason begins when there are enough of them.</summary>
        private void Deliver(Building whole)
        {
            if (WaitingMason(whole) is not { } mason) return;
            mason.Follows = 0;
            if (++mason.CellsLeveled >= KindOf(whole).Sleds) Start(mason, whole);
        }

        // ---- Masons and carpenters.

        public bool Send(Building guild, int type, int image)
        {
            foreach (var each in All.Where(whole => Needs(whole, type) && WorkerOf(whole) == null).ToArray())
            {
                var whole = each;
                if (RoadTo(whole) is not { } road || sleds.Send(type, guild, road, whole.Id, Going, image) is not { } worker) continue;
                whole.CliffWorker = worker.Id;
                return true;
            }
            return false;
        }

        public bool Employs(Figure figure) => _city.Building(figure.Target) is { InUse: true } target && AlexandrianMonument.OfType(target.Type) != null;

        public bool Move(Figure figure, int walkingImage)
        {
            var whole = _city.Building(figure.Target);
            if (figure.Action == Going)
            {
                if (walking.Walk(figure))
                {
                    Walking.Animate(figure, walkingImage);
                    return true;
                }
                if (TaskOf(whole, figure.Type) is not { } task) return false;
                figure.IsHidden = true; // he shows on the monument
                (figure.Action, figure.Wait, figure.CellsLeveled, figure.Follows) = (Expecting, figure.Type == Monuments.Carpenter ? task.Time : 0, 0, 0);
                return true;
            }
            if (figure.Action != Raising && !(figure.Action == Scaffolding && figure.Type == Monuments.Carpenter)) return figure.Action == Expecting;
            if (--figure.Wait > 0) return true;
            Finish(whole, figure.Type);
            whole.CliffWorker = 0;
            figure.IsHidden   = false;
            return false;
        }

        private void Finish(Building whole, int figure)
        {
            var kind = KindOf(whole);
            whole.TradesDone |= BitOf(figure);
            if (Needs(whole, Monuments.Stonemason) || Needs(whole, Monuments.Carpenter)) return;
            whole.TradesDone = 0;
            Begin(whole, whole.PartStage + 1);
            if (!IsDone(whole)) return;
            whole.IsMonumentDone = true;
            Finished?.Invoke(kind.Message);
        }

        private void Begin(Building whole, int stage)
        {
            bool wasClearing = IsClearing(whole);
            var parts = PartsOf(whole);
            foreach (var each in parts)
            {
                var part = each;
                part.PartStage = (byte)stage;
            }
            scene.Map.ShowStage(KindOf(whole), stage);
            foreach (var each in parts.Take(KindOf(whole).Parts.Count))
            {
                var part = each;
                if (wasClearing && part.HasRoad) part.Road = DoorOf(whole, part);
                Show(part, whole);
            }
        }

        /// <summary>Draws one that was finished in a mission before.</summary>
        public void ShowInherited(Building whole)
        {
            scene.Map.ShowStage(KindOf(whole), whole.PartStage);
            foreach (var part in PartsOf(whole).Take(KindOf(whole).Parts.Count)) Show(part, whole);
        }

        private void Show(Building part, Building whole)
        {
            var kind = KindOf(whole);
            if (kind.FirstStage == 0)
            {
                scene.Show(part, kind.ImageAt(part.Level, part.PartStage)!.Value);
                return;
            }
            foreach (var at in CityScene.SquareFrom(part))
            {
                var terrain = part.PartStage < kind.FirstStage ? scene.Map.TerrainAt(at.X, at.Y) | Terrain.OpenSite : Terrain.Building;
                scene.SetCell(at, kind.ImageAt(part.Level, part.PartStage) is { } image
                    ? new CityCell(scene.Map.NumberOf(image), CityMap.EdgeOf(at.X - part.X, at.Y - part.Y, part.Size), terrain)
                    : new CityCell(scene.Map.NumberOf(MonumentPlan.Dirt(scene.Map.RandomAt(at.X, at.Y))), CityMap.SingleCell, terrain));
            }
        }

        /// <summary>Those who work there, seen from the cell on the left of the anchor.</summary>
        public IEnumerable<ScaffoldWorker> OnScaffold()
        {
            foreach (var whole in All.Where(whole => !IsDone(whole)))
            {
                if (WorkerOf(whole) is not { Action: Expecting or Raising } figure || TaskOf(whole, figure.Type) is not { } task) continue;
                bool isCarpenter = figure.Type == Monuments.Carpenter;
                int step  = task.Time - figure.Wait;
                var place = !isCarpenter && figure.Action == Expecting ? KindOf(whole).WaitingPlace : KindOf(whole).PlaceIn(task, step);
                var (image, frames, sides) = AbuSimbelWorks.LookOf(place.Act, isCarpenter);
                var anchor = _city.Building(whole.Id + KindOf(whole).Anchor);
                yield return new ScaffoldWorker(figure, (anchor.X, anchor.Y + anchor.Size - 1), anchor.Size, image + sides * (step % frames), place.Side, sides, place.X, place.Y,
                    KindOf(whole) == AlexandrianMonument.Library ? Reversals.AreaOfLibrary(whole) : null);
            }
        }
    }
}
