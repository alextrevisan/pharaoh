using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the sun temple of the city. While the obelisk is carved, peasants clear the yard. Then come the vestibule,
    /// the wall around, the gardens and, at last, the temple before the gate: for each piece of these a peasant clears the
    /// ground, a mason goes there, and a sled brings him the sandstone.
    /// </summary>
    internal class SunTemples(CityScene scene, Walking walking, Storage storage, Sleds sleds) : SandstoneWorks(scene, walking, storage, sleds)
    {
        private const FigureAction Carving = (FigureAction)10;

        protected override int Type      => SunTemple.Type;
        protected override int CountOf(Building temple) => SunTemple.Parts.Count;
        protected override int Sandstone => SunTemple.Sandstone;
        public override int Points       => SunTemple.Points;
        public override int NumberOf(Building temple) => SunTemple.Number;

        public override bool IsDone(Building temple) => (temple.TempleWorks & TempleWorks.Foretemple) != 0;

        /// <summary>The scenario asks for one more than there are.</summary>
        public override bool CanBuild(int type) => All.Count() < City.Scenario.Monuments.Count(monument => monument == SunTemple.Number);

        private static TemplePart KindOf(Building part) => SunTemple.Parts[part.Level].Kind;

        public override int ProgressOf(Building temple) => PartsOf(temple).Sum(part => part.PartStage) * 100 / SunTemple.AllStages;
        protected override int Loads => SunTemple.Parts.Select(part => part.Kind).Where(IsOfMasons).Sum(kind => SunTemple.LastStage(kind) - 1);
        protected override int LoadsTold => SunTemple.Sandstone / Sleds.Units;
        protected override int LoadsLeft(Building temple) => PartsOf(temple).Where(part => IsOfMasons(KindOf(part)))
            .Sum(part => SunTemple.LastStage(KindOf(part)) - Math.Max(1, (int)part.PartStage));
        private static bool IsOfMasons(TemplePart kind) => kind != TemplePart.Obelisk && !SunTemple.IsYard(kind);

        /// <summary>Makes the parts of one that was just put on the map.</summary>
        public override bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var (x, y) = SunTemple.Handle;
            if (Create(cells, [.. SunTemple.Parts.Select(part => (part.X + x, part.Y + y, part.Size))], SunTemple.Number) is { } parts) ShowObelisk(parts[0]);
            return true;
        }

        // ---- What there is to do.

        protected override bool NeedsPeasant(Building part, Building temple) => SunTemple.IsYard(KindOf(part))
            ? part.PartStage == 0 || part.PartStage == 1 && Has(temple, TempleWorks.ClearedYard | TempleWorks.Obelisk)
            : part.PartStage == 0 && CanStart(part, temple);

        protected override bool NeedsMason(Building part, Building temple) => !SunTemple.IsYard(KindOf(part))
            && part.PartStage > 0 && part.PartStage < SunTemple.LastStage(KindOf(part)) && CanStart(part, temple);

        private static bool CanStart(Building part, Building temple) => KindOf(part) switch
        {
            TemplePart.Obelisk    => false, // it has its own tasks
            TemplePart.Vestibule  => Has(temple, TempleWorks.Obelisk),
            TemplePart.Foretemple => Has(temple, TempleWorks.Walls | TempleWorks.Yard),
            _                     => Has(temple, TempleWorks.Vestibule),
        };
        private static bool Has(Building temple, TempleWorks needed) => (temple.TempleWorks & needed) == needed;

        private bool IsAtObelisk(Building temple, int figure) => City.Figures().Any(f => f.Type == figure && f.Target == temple.Id && f.Action is Going or Carving);
        /// <summary>The obelisk is not ready, and its next task is for this guild.</summary>
        public static bool IsObeliskFor(Building temple, int figure) =>
            !Has(temple, TempleWorks.Obelisk) && SunTemple.IsForCarpenter(temple.PartStage) == (figure == Monuments.Carpenter);

        protected override int? TargetFor(Building temple, int figure) =>
            IsObeliskFor(temple, figure) ? IsAtObelisk(temple, figure) ? null : temple.Id
            : figure == Monuments.Stonemason ? NextFor(temple, NeedsMason, MasonsOf(temple))?.Id : null;

        public override bool Move(Figure figure, int walkingImage)
        {
            var part = City.Building(figure.Target);
            return part.Level == 0 ? Carve(figure, part, walkingImage) : Lay(figure, part, walkingImage);
        }

        private bool Carve(Figure figure, Building temple, int walkingImage)
        {
            if (figure.Action == Going)
            {
                if (Walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else (figure.Action, figure.Wait, figure.Frame) = (Carving, 0, 0);
                return true;
            }
            if (figure.Action != Carving) return false;
            if (figure.Wait > 0 && --figure.Wait == 0) Advance(temple, temple);
            if (figure.Wait > 0) return true;

            figure.IsHidden = IsObeliskFor(temple, figure.Type) && WorkerOf(temple) == null; // the scaffold shows him
            if (figure.IsHidden) figure.Wait = SunTemple.TimeFor(temple.PartStage);
            return figure.IsHidden;
        }

        // ---- The parts.

        protected override void Clear(Building part, Building temple) => Advance(part, temple);
        protected override void LayStone(Building part, Building temple) => Advance(part, temple);

        private void Advance(Building part, Building temple)
        {
            part.PartStage++;
            if (part.Level == 0) ShowObelisk(part);
            else if (part.PartStage == SunTemple.LastStage(KindOf(part))) ShowReady(part, SunTemple.ImageOf(KindOf(part)), SunTemple.IsYard(KindOf(part)));
            else if (part.PartStage == 1) ShowCleared(part);

            var parts = PartsOf(temple);
            if (Are(kind => kind == TemplePart.Obelisk)) temple.TempleWorks |= TempleWorks.Obelisk;
            if (parts.Where(each => SunTemple.IsYard(KindOf(each))).All(each => each.PartStage > 0)) temple.TempleWorks |= TempleWorks.ClearedYard;
            if (Are(kind => kind == TemplePart.Vestibule)) temple.TempleWorks |= TempleWorks.Vestibule;
            if (Are(SunTemple.IsWall)) temple.TempleWorks |= TempleWorks.Walls;
            if (Are(SunTemple.IsYard)) temple.TempleWorks |= TempleWorks.Yard;
            if (!IsDone(temple) && Are(kind => kind == TemplePart.Foretemple))
            {
                temple.TempleWorks |= TempleWorks.Foretemple;
                Finish("sun_temple");
            }

            bool Are(Func<TemplePart, bool> which) => parts.Where(each => which(KindOf(each))).All(each => each.PartStage >= SunTemple.LastStage(KindOf(each)));
        }

        private void ShowObelisk(Building temple)
        {
            Scene.Map.ShowSite(temple.MonumentSize, SunTemple.FileAt(temple.PartStage));
            Scene.Show(temple, GameImage.OfSite(temple.MonumentSize));
        }

        private Figure? WorkerOf(Building temple) => City.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == temple.Id
            && f.Action == Carving && f.Wait > 0).FirstOrNull();

        /// <summary>The one on the scaffold, seen from the cell on the left of the obelisk.</summary>
        public ScaffoldWorker? OnScaffold()
        {
            if (UnderWay is not { } temple || Has(temple, TempleWorks.Obelisk) || WorkerOf(temple) is not { } figure) return null;
            int stage = temple.PartStage, step = SunTemple.TimeFor(stage) - figure.Wait;
            return ScaffoldWorker.At(temple, figure, SunTemple.PlaceIn(stage, step), SunTemple.SideOf(stage), step);
        }
    }

    /// <summary>Someone on the scaffold of an obelisk, in pixels from the corner of a cell.</summary>
    /// <param name="Cell">The one at the left of a square of this size.</param>
    /// <param name="First">His image if he looked to the first of the sides.</param>
    /// <param name="Front">The ground of the monument, if it looks like in a mirror after each turn of the view.</param>
    internal readonly record struct ScaffoldWorker(Figure Figure, (int X, int Y) Cell, int Size, int First, int Side, int Sides, int X, int Y, (int X, int Y, int Width, int Height)? Front = null)
    {
        public int Image => First + Side;

        /// <summary>The same after some turns of the view. The cell is the one that is now at the left.</summary>
        public ScaffoldWorker Turned(int size, int turn)
        {
            if (turn == 0) return this;
            if (Front is not { } area) return this with { Cell = Turning.LeftOf(Cell.X, Cell.Y, Size, turn) };
            const int cellWidth = 60;
            bool isMirrored = turn % 2 != 0;
            var (north, south) = (Turning.ToView(area.X, area.Y, size, turn), Turning.ToView(area.X + area.Width - 1, area.Y + area.Height - 1, size, turn));
            var (x, y) = (Cell.X - area.X, Cell.Y - area.Y);
            if (isMirrored) (x, y) = (y - Size + 1, x + Size - 1);
            var cell = Turning.FromView(Math.Min(north.X, south.X) + x, Math.Min(north.Y, south.Y) + y, size, turn);
            return this with { Cell = cell, X = isMirrored ? Size * cellWidth - X : X, Side = isMirrored ? (Sides == 2 ? 1 - Side : (Sides - Side) % Sides) : Side };
        }

        /// <param name="workSide">The side to look to while he is not on his way to another place.</param>
        public static ScaffoldWorker At(Building obelisk, Figure figure, (int X, int Y, int? Side) place, int workSide, int step)
        {
            var (walk, work, frames) = figure.Type == Monuments.Carpenter
                ? (Monuments.CarpenterImage, Monuments.BuildingImage, Monuments.BuildingFrames) : (Monuments.StonemasonImage, Monuments.CarvingImage, Monuments.CarvingFrames);
            int sides = Paths.Directions.Length;
            var (first, side) = place.Side is { } way ? (walk + sides * (step % Walking.Frames), way) : (work + sides * (step % frames), workSide);
            return new ScaffoldWorker(figure, (obelisk.X, obelisk.Y + obelisk.Size - 1), obelisk.Size, first, side, sides, place.X, place.Y);
        }
    }
}
