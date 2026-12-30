using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the sphinx of the city. Each stage has up to three tasks, and someone from the guilds of the carpenters and
    /// the masons does each one of them and goes home. When they are all done the next stage begins.
    /// </summary>
    internal class Sphinxes(CityScene scene, Walking walking) : MultiPartWorks(scene, walking)
    {
        private const FigureAction Going = (FigureAction)9, Working = (FigureAction)10;

        /// <summary>The piece on the west, which stands for the whole. There is never another.</summary>
        public Building? Whole => City.Buildings().Where(b => b.Type == Sphinx.Type && b.Previous == 0).FirstOrNull();
        private Building[] Pieces => City.Buildings().Where(b => b.Type == Sphinx.Type).ToArray();
        private Building? UnderWay => City.SphinxStage < Sphinx.Finished ? Whole : null;

        /// <summary>From 0 to 100.</summary>
        public int Progress => Whole == null ? 0 : Sphinx.ProgressOf(City.SphinxStage);

        public override IEnumerable<Building> All => Whole is { } whole ? [whole] : [];
        public override int NumberOf(Building whole) => Sphinx.Number;
        public override int PointsOf(Building whole) => Sphinx.Points;
        public override int ProgressOf(Building whole) => Progress;
        public override bool Has(int type) => type == Sphinx.Type;

        // The pieces are found by their type. Saved games may add to the number of each one, which then does not tell the first.
        protected override int CountOf(Building whole) => Sphinx.Pieces;
        public override Building WholeOf(Building piece) => Whole ?? piece;
        public override Building[] PartsOf(Building whole) => Pieces;
        public override IReadOnlyCollection<(int X, int Y)> CellsOf(Building piece) => Scene.CellsOf(Pieces);

        public override bool CanBuild(int type) => Whole == null;

        /// <summary>Makes the pieces of one that was just put on the map.</summary>
        public override bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var places = Enumerable.Range(0, Sphinx.Pieces).Select(i => (X: i * Sphinx.PieceSize, Y: 0, Size: Sphinx.PieceSize)).ToArray();
            if (CornerOf(GroundOf(cells, Terrain.Building | Terrain.Road, Terrain.Building), places) is not { } corner) return true;
            if (CreateParts(Sphinx.Type, corner, places, (piece, i) => (piece.Level, piece.Sector, piece.IsFireproof) = (i, Sector.None, true)) == null) return true;
            City.SphinxStage = 1;
            Show();
            return true;
        }

        public override void Remove(Building piece)
        {
            base.Remove(piece);
            City.SphinxStage = 0;
        }

        private static int FigureFor(int task) => Sphinx.IsForCarpenter(task) ? Monuments.Carpenter : Monuments.Stonemason;

        /// <summary>The tasks of now that nobody has done nor is doing.</summary>
        private IEnumerable<int> FreeTasks(Building whole)
        {
            var taken = WorkersOn(whole).Select(f => f.Amount).ToHashSet();
            return Sphinx.TasksOf(City.SphinxStage).Where((task, i) => (whole.TasksDone & 1 << i) == 0 && !taken.Contains(task));
        }

        private IEnumerable<Figure> WorkersOn(Building whole) =>
            City.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == whole.Id && f.Action == Working && f.Wait > 0);

        /// <summary>Someone from this guild is needed there now.</summary>
        public bool Needs(int figure) => UnderWay is { } whole && FreeTasks(whole).Any(task => FigureFor(task) == figure);
        /// <summary>Someone from this guild is there or on the way.</summary>
        public bool HasWorker(int figure) => UnderWay is { } whole && City.Figures().Any(f => f.Type == figure && f.Target == whole.Id && f.Action is Going or Working);

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        public override bool Send(Building guild, int type, int image)
        {
            if (!Needs(type) || UnderWay is not { } whole || RoadTo(whole) is not { } road) return false;
            if (Walking.Appear(type, guild.Road, Going) is not { } figure) return false;
            (figure.Building, figure.Target, figure.Image) = (guild.Id, whole.Id, image);
            if (Walking.Head(figure, road)) return true;
            City.FigureStore.Delete(figure);
            return false;
        }

        private (int X, int Y)? RoadTo(Building whole)
        {
            var networks = Paths.RoadNetworks(Scene.Map);
            var pieces   = Pieces;
            return pieces.Select(piece => Paths.RoadBeside(Scene.Map, piece.X, piece.Y, piece.Size, networks)).FirstOrDefault(road => road != null)
                ?? pieces.Select(piece => Paths.RoadNear(Scene.Map, piece.X, piece.Y, piece.Size)).FirstOrDefault(road => road != null);
        }

        public override bool Employs(Figure figure) => City.Building(figure.Target) is { InUse: true, Type: Sphinx.Type };

        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        public override bool Move(Figure figure, int walkingImage)
        {
            if (figure.Action == Going)
            {
                if (Walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else (figure.Action, figure.Wait, figure.Frame) = (Working, 0, 0);
                return true;
            }
            if (figure.Action != Working) return false;
            if (figure.Wait > 0)
            {
                if (--figure.Wait > 0) return true;
                Finish(City.Building(figure.Target), figure.Amount);
            }
            else if (UnderWay is { } whole && FreeTasks(whole).Where(task => FigureFor(task) == figure.Type).FirstOrNull() is { } task)
            {
                (figure.Amount, figure.Wait) = (task, Sphinx.TimeFor(task));
                figure.IsHidden = true; // he shows on the stone
                return true;
            }
            figure.IsHidden = false;
            return false;
        }

        private void Finish(Building whole, int task)
        {
            var tasks = Sphinx.TasksOf(City.SphinxStage).ToList();
            if (!tasks.Contains(task)) return;
            whole.TasksDone |= (byte)(1 << tasks.IndexOf(task));
            if (whole.TasksDone != (1 << tasks.Count) - 1) return;
            whole.TasksDone = 0;
            City.SphinxStage++;
            Show();
            if (City.SphinxStage == Sphinx.Finished) Finish("sphinx");
        }

        private void Show()
        {
            foreach (var piece in Pieces)
            {
                Scene.Map.ShowSite(Sphinx.PieceOf(piece.Level), Sphinx.FileAt(Sphinx.PieceOf(piece.Level), City.SphinxStage));
                Scene.Show(piece, Sphinx.OnSite(Sphinx.PieceOf(piece.Level)));
            }
        }

        /// <summary>Those who work on the stone, seen from the cell on the left of the last piece.</summary>
        public IEnumerable<ScaffoldWorker> OnStone()
        {
            if (UnderWay is not { } whole) yield break;
            var last = Pieces.MaxBy(piece => Sphinx.PieceOf(piece.Level));
            foreach (var figure in WorkersOn(whole))
            {
                int step = Sphinx.TimeFor(figure.Amount) - figure.Wait;
                yield return ScaffoldWorker.At(last, figure, Sphinx.PlaceIn(figure.Amount, step), 0, step) with { Front = Reversals.AreaOfSphinx(whole) };
            }
        }
    }
}
