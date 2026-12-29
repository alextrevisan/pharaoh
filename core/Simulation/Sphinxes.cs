using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the sphinx of the city. Each stage has up to three tasks, and someone from the guilds of the carpenters and
    /// the masons does each one of them and goes home. When they are all done the next stage begins.
    /// </summary>
    internal class Sphinxes(CityScene scene, Walking walking) : IMonumentWorks
    {
        private const FigureAction Going = (FigureAction)9, Working = (FigureAction)10;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last task is done.</summary>
        public event Action<string>? Finished;

        /// <summary>The piece on the west, which stands for the whole. There is never another.</summary>
        public Building? Whole => _city.Buildings().Where(b => b.Type == Sphinx.Type && b.Previous == 0).FirstOrNull();
        private Building? UnderWay => _city.SphinxStage < Sphinx.Finished ? Whole : null;

        /// <summary>From 0 to 100.</summary>
        public int Progress => Whole == null ? 0 : Sphinx.ProgressOf(_city.SphinxStage);

        public IEnumerable<Building> All => Whole is { } whole ? [whole] : [];
        public int NumberOf(Building whole) => Sphinx.Number;
        public int PointsOf(Building whole) => Sphinx.Points;
        public int ProgressOf(Building whole) => Progress;
        public bool Has(int type) => type == Sphinx.Type;
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building piece) => scene.CellsOf(_city.Buildings().Where(b => b.Type == Sphinx.Type));

        public bool CanBuild(int type) => Whole == null;

        /// <summary>Makes the pieces of one that was just put on the map.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road)) == Terrain.Building && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != Sphinx.Pieces * Sphinx.PieceSize * Sphinx.PieceSize) return true;
            var (west, north) = (ground.Min(at => at.X), ground.Min(at => at.Y));

            if (_city.NewBuildings(Sphinx.Pieces) is not { } pieces) return true;
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                piece.Create(Sphinx.Type, west + i * Sphinx.PieceSize, north, Sphinx.PieceSize, scene.Map);
                piece.Level       = i;
                piece.Sector      = Sector.None;
                piece.IsFireproof = true;
                if (i > 0) (piece.Previous, pieces[i - 1].Next) = (pieces[i - 1].Id, piece.Id);
                foreach (var at in CityScene.SquareFrom(piece)) _city.SetBuildingAt(at.X, at.Y, piece.Id);
            }
            _city.SphinxStage = 1;
            Show();
            return true;
        }

        /// <summary>All the pieces go together.</summary>
        public void Remove(Building piece)
        {
            foreach (var each in _city.Buildings().Where(b => b.Type == Sphinx.Type).ToArray()) scene.Remove(each);
            _city.SphinxStage = 0;
        }

        private static int FigureFor(int task) => Sphinx.IsForCarpenter(task) ? Monuments.Carpenter : Monuments.Stonemason;

        /// <summary>The tasks of now that nobody has done nor is doing.</summary>
        private IEnumerable<int> FreeTasks(Building whole)
        {
            var taken = WorkersOn(whole).Select(f => f.Amount).ToHashSet();
            return Sphinx.TasksOf(_city.SphinxStage).Where((task, i) => (whole.TasksDone & 1 << i) == 0 && !taken.Contains(task));
        }

        private IEnumerable<Figure> WorkersOn(Building whole) =>
            _city.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == whole.Id && f.Action == Working && f.Wait > 0);

        /// <summary>Someone from this guild is needed there now.</summary>
        public bool Needs(int figure) => UnderWay is { } whole && FreeTasks(whole).Any(task => FigureFor(task) == figure);
        /// <summary>Someone from this guild is there or on the way.</summary>
        public bool HasWorker(int figure) => UnderWay is { } whole && _city.Figures().Any(f => f.Type == figure && f.Target == whole.Id && f.Action is Going or Working);

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        public bool Send(Building guild, int type, int image)
        {
            if (!Needs(type) || UnderWay is not { } whole || RoadTo(whole) is not { } road) return false;
            if (walking.Appear(type, guild.Road, Going) is not { } figure) return false;
            (figure.Building, figure.Target, figure.Image) = (guild.Id, whole.Id, image);
            if (walking.Head(figure, road)) return true;
            _city.DeleteFigure(figure);
            return false;
        }

        private (int X, int Y)? RoadTo(Building whole)
        {
            var networks = Paths.RoadNetworks(scene.Map);
            var pieces   = _city.Buildings().Where(b => b.Type == Sphinx.Type).ToArray();
            return pieces.Select(piece => Paths.RoadBeside(scene.Map, piece.X, piece.Y, piece.Size, networks)).FirstOrDefault(road => road != null)
                ?? pieces.Select(piece => Paths.RoadNear(scene.Map, piece.X, piece.Y, piece.Size)).FirstOrDefault(road => road != null);
        }

        public bool Employs(Figure figure) => _city.Building(figure.Target) is { InUse: true, Type: Sphinx.Type };

        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        public bool Move(Figure figure, int walkingImage)
        {
            if (figure.Action == Going)
            {
                if (walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else (figure.Action, figure.Wait, figure.Frame) = (Working, 0, 0);
                return true;
            }
            if (figure.Action != Working) return false;
            if (figure.Wait > 0)
            {
                if (--figure.Wait > 0) return true;
                Finish(_city.Building(figure.Target), figure.Amount);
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
            var tasks = Sphinx.TasksOf(_city.SphinxStage).ToList();
            if (!tasks.Contains(task)) return;
            whole.TasksDone |= (byte)(1 << tasks.IndexOf(task));
            if (whole.TasksDone != (1 << tasks.Count) - 1) return;
            whole.TasksDone = 0;
            _city.SphinxStage++;
            Show();
            if (_city.SphinxStage == Sphinx.Finished) Finished?.Invoke("sphinx");
        }

        private void Show()
        {
            foreach (var piece in _city.Buildings().Where(b => b.Type == Sphinx.Type).ToArray())
            {
                scene.Map.ShowSite(Sphinx.PieceOf(piece), Sphinx.FileAt(Sphinx.PieceOf(piece), _city.SphinxStage));
                scene.Show(piece, Sphinx.OnSite(Sphinx.PieceOf(piece)));
            }
        }

        /// <summary>Those who work on the stone, seen from the cell on the left of the last piece.</summary>
        public IEnumerable<ScaffoldWorker> OnStone()
        {
            if (UnderWay is not { } whole) yield break;
            var last = _city.Buildings().Where(b => b.Type == Sphinx.Type).MaxBy(Sphinx.PieceOf);
            foreach (var figure in WorkersOn(whole))
            {
                int step = Sphinx.TimeFor(figure.Amount) - figure.Wait;
                yield return ScaffoldWorker.At(last, figure, Sphinx.PlaceIn(figure.Amount, step), 0, step) with { Front = Reversals.AreaOfSphinx(whole) };
            }
        }
    }
}
