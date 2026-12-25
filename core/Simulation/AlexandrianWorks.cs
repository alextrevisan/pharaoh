using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the monuments of Alexandria. Only one person works on each at a time. In every stage a mason comes, waits
    /// for the sleds that the peasants bring, and builds; some stages also need a carpenter.
    /// </summary>
    internal class AlexandrianWorks(CityScene scene, Walking walking, Storage storage, Sleds sleds) : IMonumentWorks
    {
        // The actions are those of the original.
        private const FigureAction Going = (FigureAction)9, Expecting = (FigureAction)10, Raising = (FigureAction)11, Scaffolding = (FigureAction)10,
            HaulingToPharos = (FigureAction)35, HaulingToCaesareum = (FigureAction)34;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last stage of one is done.</summary>
        public event Action<AlexandrianMonument>? Finished;

        // ---- The buildings.

        public IEnumerable<Building> All => _city.Buildings().Where(b => b.InUse && b.Level == 0 && AlexandrianMonument.OfType(b.Type) != null);
        public static AlexandrianMonument KindOf(Building part) => AlexandrianMonument.OfType(part.Type)!;
        public int NumberOf(Building whole) => KindOf(whole).Number;
        public int PointsOf(Building whole) => KindOf(whole).Points;
        public int ProgressOf(Building whole) => KindOf(whole).ProgressOf(whole.PartStage);
        public static bool IsDone(Building whole) => whole.PartStage >= KindOf(whole).Finished;
        /// <summary>The first part of the one that a part belongs to.</summary>
        public Building WholeOf(Building part) => _city.Building(part.Id - part.Level);
        private static int CountOf(AlexandrianMonument kind) => kind.Parts.Count + (kind.OwnsDoor ? 1 : 0);

        /// <summary>There is never more than one of each.</summary>
        public bool CanBuild(AlexandrianMonument kind) => All.All(whole => whole.Type != kind.Type);

        /// <summary>Makes the parts of one that was just put on the map.</summary>
        public void Build(AlexandrianMonument kind, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.OpenSite)) == Terrain.Building && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != kind.Parts.Sum(part => part.Size * part.Size)) return;
            var (x, y) = (ground.Min(at => at.X) - kind.Parts.Min(part => part.X), ground.Min(at => at.Y) - kind.Parts.Min(part => part.Y));
            int place  = _city.Scenario.Monuments.TakeWhile(number => number != kind.Number).Count();

            if (_city.NewBuildings(CountOf(kind)) is not { } parts) return;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var plan = i < kind.Parts.Count ? kind.Parts[i] : (kind.Door.X, kind.Door.Y, Size: 1);
                part.Create(kind.Type, x + plan.X, y + plan.Y, plan.Size, scene.Map);
                part.StartInSite(i, place);
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) _city.SetBuildingAt(at.X, at.Y, part.Id);
            }
            scene.Map.ShowStage(kind, 0);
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
                var door = (X: whole.X - kind.Parts[0].X + kind.Door.X, Y: whole.Y - kind.Parts[0].Y + kind.Door.Y);
                int distance = !scene.Map.Contains(door.X, door.Y) ? 0 : kind.OwnsDoor ? NextTo(door, distances) : distances[door.X, door.Y];
                foreach (var each in Enumerable.Range(whole.Id, CountOf(kind)).Select(_city.Building).ToArray())
                {
                    var part = each;
                    (part.EntryDistance, part.Road) = (distance, distance > 0 ? door : (0, 0));
                }
            }
        }

        // The door is a part of the monument, and nobody goes through it.
        private int NextTo((int X, int Y) door, int[,] distances) => Enumerable.Range(0, Paths.Directions.Length / 2).Select(side => Paths.Directions[side * 2])
            .Select(way => (X: door.X + way.X, Y: door.Y + way.Y)).Where(at => scene.Map.Contains(at.X, at.Y) && distances[at.X, at.Y] > 0)
            .Select(at => distances[at.X, at.Y] + 1).DefaultIfEmpty(0).Min();

        /// <summary>Someone of this trade still has something to do in this stage.</summary>
        public static bool Needs(Building whole, int figure) => TaskOf(whole, figure) != null;
        private static AlexandrianMonument.Task? TaskOf(Building whole, int figure) =>
            (whole.TradesDone & BitOf(figure)) != 0 ? null : KindOf(whole).TaskFor(whole.PartStage, figure == Monuments.Carpenter);
        private static byte BitOf(int figure) => figure == Monuments.Carpenter ? (byte)2 : (byte)1;

        /// <summary>Who works there or is on the way.</summary>
        private Figure? WorkerOf(Building whole) => _city.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == whole.Id
            && f.Action is Going or Expecting or Raising).Select(f => (Figure?)f).FirstOrDefault();
        private Figure? WaitingMason(Building whole) => WorkerOf(whole) is { Type: Monuments.Stonemason, Action: Expecting } mason ? mason : null;

        /// <summary>What a mason waits for, or null if none does.</summary>
        public int? MissingFor(Building whole) => WaitingMason(whole) == null ? null : KindOf(whole).MaterialAt(whole.PartStage);

        // ---- Peasants, who only haul the stone.

        public bool SendPeasant(Building camp)
        {
            foreach (var each in All.Where(whole => !IsDone(whole)).ToArray())
            {
                var whole = each;
                if (WaitingMason(whole) is not { } mason || PeasantsOf(whole).Any() || RoadTo(whole) is not { } road) continue;
                int material = KindOf(whole).MaterialAt(whole.PartStage);
                if (sleds.YardFor(road, material) is not { } yard || sleds.Send(Farming.Peasant, camp, yard.Road, yard.Id, Monuments.ToYard, Farming.PeasantImage) is not { } peasant) continue;
                (peasant.Home, peasant.Resource, peasant.Follows, mason.Follows) = (whole.Id, (byte)material, mason.Id, peasant.Id);
                return true;
            }
            return false;
        }

        private IEnumerable<Figure> PeasantsOf(Building whole) => _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == whole.Id && (f.Action == Monuments.ToYard || IsHauling(f)));
        private static bool IsHauling(Figure peasant) => peasant.Action is HaulingToPharos or HaulingToCaesareum;

        public bool HasPeasant(Figure peasant) => _city.Building(peasant.Home) is { InUse: true } home && AlexandrianMonument.OfType(home.Type) != null;

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var whole = _city.Building(peasant.Home);
            if (peasant.Action == Monuments.ToYard)
            {
                if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                else if (RoadTo(whole) is not { } road || !sleds.Load(peasant, road, peasant.Resource)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                else peasant.Action = whole.Type == AlexandrianMonument.Pharos.Type ? HaulingToPharos : HaulingToCaesareum;
            }
            else if (IsHauling(peasant) && walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
            else
            {
                if (IsHauling(peasant)) Deliver(whole);
                _city.DeleteFigure(peasant);
            }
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
            (whole.PartStage, whole.TradesDone) = ((byte)(whole.PartStage + 1), 0);
            scene.Map.ShowStage(kind, whole.PartStage);
            for (int i = 0; i < kind.Parts.Count; i++) scene.Show(_city.Building(whole.Id + i), kind.ImageAt(i, whole.PartStage));
            if (!IsDone(whole)) return;
            whole.IsMonumentDone = true;
            Finished?.Invoke(kind);
        }

        /// <summary>Those who work there, seen from the cell on the left of the first part.</summary>
        public IEnumerable<ScaffoldWorker> OnScaffold()
        {
            foreach (var whole in All.Where(whole => !IsDone(whole)))
            {
                if (WorkerOf(whole) is not { Action: Expecting or Raising } figure || TaskOf(whole, figure.Type) is not { } task) continue;
                bool isCarpenter = figure.Type == Monuments.Carpenter;
                int step  = task.Time - figure.Wait;
                var place = !isCarpenter && figure.Action == Expecting ? KindOf(whole).WaitingPlace : KindOf(whole).PlaceIn(task, step);
                var (image, frames, sides) = AbuSimbelWorks.LookOf(place.Act, isCarpenter);
                yield return new ScaffoldWorker(figure, (whole.X, whole.Y + whole.Size - 1), image + place.Side + sides * (step % frames), place.X, place.Y);
            }
        }
    }
}
