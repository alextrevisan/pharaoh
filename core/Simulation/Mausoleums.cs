using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the mausoleum of the city. Peasants clear the yard, and from its cells masons lay the stones of the walls.
    /// Once the lower half of them all is up, each piece needs a carpenter for its scaffold. The peasants pave the yard in the end.
    /// </summary>
    internal class Mausoleums(CityScene scene, Walking walking, Storage storage, Sleds sleds) : SandstoneWorks(scene, walking, storage, sleds)
    {
        private const FigureAction Raising = (FigureAction)10; // of a carpenter, for whom the one of the masons means to go home

        protected override int Type      => BuildingCatalog.Mausoleum;
        protected override int CountOf(Building whole) => Mausoleum.Parts.Count;
        protected override int Sandstone => Mausoleum.Sandstone;
        public override int Points       => Mausoleum.Points;
        public override int NumberOf(Building whole) => KindOf(whole)?.Number ?? 0;
        public override bool Has(int type) => Mausoleum.OfType(type) != null;

        private static MausoleumCell CellOf(Building part) => Mausoleum.Parts[part.Level];
        private Building WallOf(Building whole, int piece) => City.Building(whole.Id + piece);

        public override bool IsDone(Building whole) => Has(whole, MausoleumWorks.Walls | MausoleumWorks.Yard);

        /// <summary>The scenario asks for one more than there are.</summary>
        public override bool CanBuild(int type) => Mausoleum.OfType(type) is { } mausoleum && City.Scenario.Monuments.Contains(mausoleum.Number) && All.Count() < City.Scenario.Monuments.Count(Mausoleum.Has);

        protected override int Loads => Mausoleum.Pieces * Mausoleum.StonesOfPiece;
        protected override int LoadsLeft(Building whole) => Loads - PartsOf(whole).Take(Mausoleum.Pieces).Sum(wall => BitOperations.PopCount(wall.Stones));

        public override int ProgressOf(Building whole)
        {
            var parts = PartsOf(whole);
            return Mausoleum.ProgressOf(parts.Take(Mausoleum.Pieces).Sum(wall => BitOperations.PopCount(wall.Stones)),
                parts.Skip(Mausoleum.Pieces).Where(part => !Mausoleum.IsLionEnd(CellOf(part).Kind)).Sum(part => part.PartStage));
        }

        /// <summary>Makes the parts of one that was just put on the map.</summary>
        public override bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            if (Create(cells, [.. Mausoleum.Parts.Select(part => (part.X, part.Y, part.Size))], City.Scenario.Monuments.FirstOrDefault(Mausoleum.Has)) is not { } parts) return true;
            foreach (var part in parts) part.SetOrigin(parts[0].X - Mausoleum.Parts[0].X, parts[0].Y - Mausoleum.Parts[0].Y);
            foreach (var wall in parts.Take(Mausoleum.Pieces)) Show(wall, parts[0]);
            return true;
        }

        private static bool Has(Building whole, MausoleumWorks needed) => (whole.MausoleumWorks & needed) == needed;

        // ---- What there is to do.

        protected override bool NeedsPeasant(Building part, Building whole) => part.Level >= Mausoleum.Pieces && !Mausoleum.IsLionEnd(CellOf(part).Kind)
            && (part.PartStage == 0 || part.PartStage == 1 && Has(whole, MausoleumWorks.ClearedYard | MausoleumWorks.Walls));

        protected override bool NeedsMason(Building part, Building whole) => part.PartStage > 0 && StoneFor(part, whole) != null;

        /// <summary>The next one that can be laid from there.</summary>
        private int? StoneFor(Building part, Building whole)
        {
            if (CellOf(part) is not { Piece: { } piece } cell) return null;
            bool isLowerHalf = !Has(whole, MausoleumWorks.LowerHalf);
            if (!isLowerHalf && !Has(whole, Mausoleum.ScaffoldOf(piece))) return null;
            uint laid = WallOf(whole, piece).Stones, now = isLowerHalf ? Mausoleum.LowerStones : Mausoleum.AllStones;
            return Mausoleum.StonesFrom(cell.Corner).Where(stone => (now & ~laid & 1u << stone) != 0).FirstOrNull();
        }

        /// <summary>The lower half is up, and some of the pieces have no scaffold yet.</summary>
        public static bool NeedsScaffolds(Building whole) => Has(whole, MausoleumWorks.LowerHalf) && !Has(whole, MausoleumWorks.AllScaffolds);

        protected override int? TargetFor(Building whole, int figure)
        {
            if (figure == Monuments.Stonemason) return NextFor(whole, NeedsMason, MasonsOf(whole))?.Id;
            if (figure != Monuments.Carpenter || !NeedsScaffolds(whole)) return null;
            var taken = WorkersOf(whole, Monuments.Carpenter).Select(f => CellOf(City.Building(f.Target)).Piece).ToHashSet();
            return NextFor(whole, (part, _) => CellOf(part).Piece is { } piece && part.PartStage > 0 && !Has(whole, Mausoleum.ScaffoldOf(piece)) && !taken.Contains(piece), [])?.Id;
        }

        public override bool Move(Figure figure, int walkingImage)
        {
            var part = City.Building(figure.Target);
            return figure.Type == Monuments.Carpenter ? Raise(figure, part, walkingImage) : Lay(figure, part, walkingImage);
        }

        private bool Raise(Figure carpenter, Building part, int walkingImage)
        {
            if (carpenter.Action == Crossing && !Walking.Approach(carpenter))
            {
                (carpenter.Action, carpenter.Wait, carpenter.Frame) = (Raising, StepsOfWork, 0);
                return true;
            }
            if (carpenter.Action == Crossing)
            {
                Walking.Animate(carpenter, walkingImage);
                return true;
            }
            if (carpenter.Action != Raising) return Lay(carpenter, part, walkingImage);

            Walking.Animate(carpenter, Monuments.BuildingImage, Monuments.BuildingFrames);
            if (--carpenter.Wait > 0) return true;
            var whole = WholeOf(part);
            if (CellOf(part).Piece is { } piece)
            {
                whole.MausoleumWorks |= Mausoleum.ScaffoldOf(piece);
                Show(WallOf(whole, piece), whole);
            }
            GoOut(carpenter, whole, Leaving);
            return true;
        }

        // ---- The parts.

        protected override void LayStone(Building part, Building whole)
        {
            if (StoneFor(part, whole) is not { } stone || CellOf(part).Piece is not { } piece) return;
            var wall = WallOf(whole, piece);
            wall.Stones |= 1u << stone;
            Show(wall, whole);

            var walls = PartsOf(whole).Take(Mausoleum.Pieces).ToArray();
            if (walls.All(each => (each.Stones & Mausoleum.LowerStones) == Mausoleum.LowerStones)) whole.MausoleumWorks |= MausoleumWorks.LowerHalf;
            if (walls.All(each => each.Stones == Mausoleum.AllStones)) whole.MausoleumWorks |= MausoleumWorks.Walls;
        }

        protected override void Clear(Building part, Building whole)
        {
            Advance(part, whole);
            if (CellOf(part).Kind is MausoleumPart.NorthLion or MausoleumPart.SouthLion) Advance(City.Building(part.Id + 1), whole);

            var yard = PartsOf(whole).Skip(Mausoleum.Pieces).ToArray();
            if (yard.All(each => each.PartStage > 0)) whole.MausoleumWorks |= MausoleumWorks.ClearedYard;
            if (IsDone(whole) || yard.Any(each => each.PartStage < 2)) return;
            whole.MausoleumWorks |= MausoleumWorks.Yard;
            Finish("mausoleum");
        }

        private void Advance(Building part, Building whole)
        {
            part.PartStage++;
            if (part.PartStage == 1) ShowCleared(part);
            else if (KindOf(whole) is { } mausoleum) ShowReady(part, mausoleum.ImageOf(CellOf(part).Kind, part.IsTurned), isGround: true);
        }

        /// <summary>Which of the three it is, that only the scenario tells.</summary>
        private Mausoleum? KindOf(Building whole) => Of(City.Scenario.Monuments, whole.MonumentSize);
        internal static Mausoleum? Of(IReadOnlyList<int> asked, int place) =>
            Mausoleum.All.FirstOrDefault(each => each.Number == asked.ElementAtOrDefault(place)) ?? Mausoleum.All.FirstOrDefault(each => asked.Contains(each.Number));

        private void Show(Building wall, Building whole)
        {
            if (KindOf(whole) is not { } mausoleum) return;
            Scene.Map.ShowSite(wall.Level, mausoleum.FileAt(wall.Level, Mausoleum.StageOf(wall.Stones, Has(whole, Mausoleum.ScaffoldOf(wall.Level)))));
            Scene.Show(wall, Mausoleum.OnSite(wall.Level, wall.IsTurned));
        }
    }
}
