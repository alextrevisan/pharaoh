using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the temple of Abu Simbel. Only one person works there at a time: a carpenter who puts up or takes down a
    /// scaffold, or a mason who cuts the rock. It takes no stone, and only the wood that the carpenters bring.
    /// </summary>
    internal class AbuSimbelWorks(CityScene scene, Walking walking, Sleds sleds) : IMonumentWorks
    {
        // The actions are those of the original.
        private const FigureAction Going = (FigureAction)9, Scaffolding = (FigureAction)10, Cutting = (FigureAction)11;
        /// <summary>Someone may go on with the next pieces of work, if they are of his trade.</summary>
        private const int MostPieces = 4;
        // How far from it the cliff changes its shape.
        private const int Margin = 2;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last piece of work is done.</summary>
        public event Action<string>? Finished;

        // ---- The buildings.

        public IEnumerable<Building> All => _city.Buildings().Where(b => b.InUse && b.Type == AbuSimbel.Type && b.Level == 0);
        public int NumberOf(Building whole) => AbuSimbel.Number;
        public int PointsOf(Building whole) => AbuSimbel.Points;
        public int ProgressOf(Building whole) => AbuSimbel.ProgressOf(whole.CliffStage);
        public static bool IsDone(Building whole) => whole.CliffStage >= AbuSimbel.Finished;
        /// <summary>The first part of the one that a part belongs to.</summary>
        public Building WholeOf(Building part) => _city.Building(part.Id - part.Level);
        private IEnumerable<Building> PartsOf(Building whole) => Enumerable.Range(whole.Id, AbuSimbel.Parts.Count).Select(_city.Building);

        public bool Has(int type) => type == AbuSimbel.Type;
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => scene.CellsOfWhole(part);

        public bool CanBuild(int type) => !All.Any();

        /// <summary>Makes the parts of the one that was just put on the map.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var plan   = AbuSimbel.Parts;
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0 && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != plan.Sum(part => part.Size * part.Size)) return true;
            var (west, north) = (ground.Min(at => at.X) - plan.Min(part => part.X), ground.Min(at => at.Y) - plan.Min(part => part.Y));

            if (_city.NewBuildings(plan.Count) is not { } parts) return true;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                part.Create(AbuSimbel.Type, west + plan[i].X, north + plan[i].Y, plan[i].Size, scene.Map);
                part.Level       = i;
                part.Sector      = Sector.None;
                part.IsFireproof = true;
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) _city.SetBuildingAt(at.X, at.Y, part.Id);
            }
            ShapeAround(ground);
            return true;
        }

        /// <summary>All the parts go together.</summary>
        public void Remove(Building part)
        {
            var parts = PartsOf(WholeOf(part)).ToArray();
            var cells = parts.SelectMany(CityScene.SquareFrom).ToArray();
            foreach (var each in parts) scene.Remove(each);
            ShapeAround(cells);
        }

        /// <summary>The cliff goes on behind it.</summary>
        private void ShapeAround((int X, int Y)[] cells)
        {
            for (int y = cells.Min(at => at.Y) - Margin; y <= cells.Max(at => at.Y) + Margin; y++)
                for (int x = cells.Min(at => at.X) - Margin; x <= cells.Max(at => at.X) + Margin; x++)
                    if (Cliffs.Has(scene.Map, x, y) && scene.Map.NumberOf(Cliffs.ImageAt(scene.Map, x, y, IsCliff)) is var number && scene.Map.CellAt(x, y) is var cell && cell.Image != number)
                        scene.SetCell((x, y), cell with { Image = number, Edge = CityMap.SingleCell });
        }

        private bool IsCliff(int x, int y) => Cliffs.Has(scene.Map, x, y) || _city.BuildingAt(x, y) is not 0 and var id && _city.Building(id).Type == AbuSimbel.Type;

        /// <summary>The scaffolds that stand there now, each with the part that it is placed from.</summary>
        public IEnumerable<(Building Part, RampImage Ramp)> Scaffolds(int turn = 0)
        {
            foreach (var whole in All)
                for (int scaffold = 0; scaffold < AbuSimbel.Scaffolds; scaffold++)
                    if (whole.HasScaffold(scaffold) && AbuSimbel.ScaffoldAt(scaffold, turn) is var (part, image)) yield return (_city.Building(whole.Id + part), image);
        }

        // ---- The works.

        /// <summary>The road where the workers come to.</summary>
        public (int X, int Y)? RoadTo(Building whole)
        {
            var first = AbuSimbel.Parts[0];
            var (x, y) = (whole.X - first.X + AbuSimbel.Door.X, whole.Y - first.Y + AbuSimbel.Door.Y);
            return Paths.RoadBeside(scene.Map, x, y, 1) ?? Paths.RoadNear(scene.Map, x, y, 1);
        }

        private static int FigureFor(Building whole) => AbuSimbel.IsForCarpenter(whole.CliffStage) ? Monuments.Carpenter : Monuments.Stonemason;
        /// <summary>This is the trade that it needs now.</summary>
        public static bool Needs(Building whole, int figure) => !IsDone(whole) && FigureFor(whole) == figure;
        /// <summary>Who works there or is on the way.</summary>
        private Figure? WorkerOf(Building whole) => _city.Figures().Where(f => f.Target == whole.Id && f.Type switch
        {
            Monuments.Carpenter   => f.Action is Going or Scaffolding,
            Monuments.Stonemason  => f.Action is Going or Cutting,
            _                     => false,
        }).FirstOrNull();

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

        public bool Employs(Figure figure) => _city.Building(figure.Target) is { InUse: true, Type: AbuSimbel.Type };

        public bool Move(Figure figure, int walkingImage)
        {
            var whole = _city.Building(figure.Target);
            if (figure.Action == Going)
            {
                if (walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else if (!Begin(figure, whole)) return false;
                return true;
            }
            if (figure.Action != (figure.Type == Monuments.Carpenter ? Scaffolding : Cutting)) return false;
            if (--figure.Wait > 0) return true;
            Finish(whole);
            if (figure.Type == Monuments.Carpenter && ++figure.CellsLeveled < MostPieces && Begin(figure, whole)) return true;
            whole.CliffWorker = 0;
            figure.IsHidden    = false;
            return false;
        }

        private static bool Begin(Figure figure, Building whole)
        {
            if (!Needs(whole, figure.Type)) return false;
            (figure.Action, figure.Wait) = (figure.Type == Monuments.Carpenter ? Scaffolding : Cutting, AbuSimbel.TimeFor(whole.CliffStage));
            figure.IsHidden = true; // he shows on the scaffold
            return true;
        }

        private void Finish(Building whole)
        {
            int stage = whole.CliffStage;
            if (AbuSimbel.ScaffoldOf(stage) is { } change) whole.SetScaffold(change.Scaffold, change.Stands);
            else
            {
                var part = _city.Building(whole.Id + AbuSimbel.PartOf(stage));
                part.PartStage++;
                scene.Show(part, AbuSimbel.ImageOf(part.Level, part.PartStage));
            }
            foreach (var each in PartsOf(whole).ToArray())
            {
                var part = each;
                part.CliffStage = stage + 1;
            }
            if (IsDone(whole)) Finished?.Invoke("abu_simbel");
        }

        /// <summary>Those who work up there, seen from the cell on the left of the first part.</summary>
        public IEnumerable<ScaffoldWorker> OnScaffold()
        {
            foreach (var whole in All.Where(whole => !IsDone(whole)))
            {
                if (WorkerOf(whole) is not { Action: Scaffolding or Cutting, Wait: > 0 } figure || !Needs(whole, figure.Type)) continue;
                int step  = AbuSimbel.TimeFor(whole.CliffStage) - figure.Wait;
                var place = AbuSimbel.PlaceIn(whole.CliffStage, step);
                var (image, frames, sides) = LookOf(place.Act, figure.Type == Monuments.Carpenter);
                yield return new ScaffoldWorker(figure, (whole.X, whole.Y + whole.Size - 1), whole.Size, image + sides * (step % frames), place.Side, sides, place.X, place.Y);
            }
        }

        internal static (int Image, int Frames, int Sides) LookOf(CliffAct act, bool isCarpenter)
        {
            const int carpenterClimbing = 8145, joining = 8089, measuring = 8329, masonClimbing = 8385, climbingFrames = 12, climbingSides = 2, sides = 8, frames = 7;
            return act switch
            {
                CliffAct.Climb   => (isCarpenter ? carpenterClimbing : masonClimbing, climbingFrames, climbingSides),
                CliffAct.Build   => (Monuments.BuildingImage, Monuments.BuildingFrames, sides),
                CliffAct.Join    => (joining, frames, sides),
                CliffAct.Measure => (measuring, frames, sides),
                CliffAct.Carve   => (Monuments.CarvingImage, Monuments.CarvingFrames, sides),
                CliffAct.Wait    => (isCarpenter ? Monuments.CarpenterImage + 10 : Monuments.WaitingMasonImage, 1, sides),
                _                 => (isCarpenter ? Monuments.CarpenterImage : Monuments.StonemasonImage, Walking.Frames, sides),
            };
        }
    }
}
