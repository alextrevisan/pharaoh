using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the obelisk of the city. There is a task at a time, first for carpenters and then for masons, and whoever is
    /// there goes on to the next one if it is for the same guild.
    /// </summary>
    internal class Obelisks(CityScene scene, Walking walking, Storage storage) : IMonumentWorks
    {
        private const FigureAction Going = (FigureAction)9, Working = (FigureAction)10;

        private readonly SavedCity _city = scene.City;

        /// <summary>The last task of an obelisk is done.</summary>
        public event Action<string>? Finished;

        public IEnumerable<Building> All => _city.Buildings().Where(b => Obelisk.OfType(b.Type) != null);
        /// <summary>The one that still needs work. There is never another.</summary>
        public Building? UnderWay => All.Where(b => b.Stage < Obelisk.Carved).FirstOrNull();

        public int NumberOf(Building whole) => Obelisk.OfType(whole.Type)!.Number;
        public int PointsOf(Building whole) => Obelisk.OfType(whole.Type)!.Points;
        public int ProgressOf(Building whole) => whole.Stage;
        public bool Has(int type) => Obelisk.OfType(type) != null;
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => part.Cells();

        public bool CanBuild(int type) => Obelisk.OfType(type) is { } obelisk && CanBuild(obelisk);
        /// <summary>The scenario asks for one more like it than there are.</summary>
        public bool CanBuild(Obelisk obelisk) => All.Count(b => b.Type == obelisk.Type) < _city.Scenario.Monuments.Count(monument => monument == obelisk.Number);
        public bool HasGraniteFor(Obelisk obelisk) => storage.StockFor(StoreUsers.Monuments, BuildingCatalog.Granite) >= obelisk.Granite;

        /// <summary>It is a building of one part, and <see cref="Start"/> does the rest once it is there.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells) => false;

        /// <summary>The granite for one that was just put on the map leaves the storage yards.</summary>
        public void Start(Building building)
        {
            var obelisk = Obelisk.OfType(building.Type)!;
            building.Level = scene.Map.SiteOf(obelisk);
            building.Stage = Obelisk.Unbuilt;
            storage.TakeFromYards(StoreUsers.Monuments, BuildingCatalog.Granite, obelisk.Granite);
        }

        /// <summary>One that nobody has worked on yet gives the granite back when it goes.</summary>
        public void Remove(Building building)
        {
            var obelisk = Obelisk.OfType(building.Type)!;
            scene.Map.ShowSite(building.Level, obelisk.FileAt(Obelisk.Unbuilt));
            if (building.Stage <= Obelisk.Unbuilt)
            {
                int left = obelisk.Granite;
                foreach (var yard in Yards()) left -= storage.Add(yard, BuildingCatalog.Granite, left);
            }
            scene.Remove(building);
        }

        private Building[] Yards() => _city.Buildings().Where(b => b.Type == BuildingCatalog.StorageYard).ToArray();

        /// <summary>Someone from this guild is needed there now.</summary>
        public bool Needs(int figure) => UnderWay is { } building && WorkerFor(building) == figure && WorkerOf(building) == null;
        /// <summary>Someone from this guild is there or on the way.</summary>
        public bool HasWorker(int figure) => UnderWay is { } building && _city.Figures().Any(f => f.Type == figure && f.Target == building.Id && f.Action is Going or Working);

        /// <summary>The figure that does the task of now.</summary>
        public static int WorkerFor(Building building)
        {
            var obelisk = Obelisk.OfType(building.Type)!;
            return obelisk.IsForCarpenter(obelisk.TaskAt(building.Stage)) ? Monuments.Carpenter : Monuments.Stonemason;
        }

        private Figure? WorkerOf(Building building) =>
            _city.Figures().Where(f => f.Type is Monuments.Carpenter or Monuments.Stonemason && f.Target == building.Id && f.Action == Working && f.Wait > 0).FirstOrNull();

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        public bool Send(Building guild, int type, int image)
        {
            if (!Needs(type) || UnderWay is not { } building || RoadTo(building) is not { } road) return false;
            if (walking.Appear(type, guild.Road, Going) is not { } figure) return false;
            (figure.Building, figure.Target, figure.Image) = (guild.Id, building.Id, image);
            if (walking.Head(figure, road)) return true;
            _city.FigureStore.Delete(figure);
            return false;
        }

        private (int X, int Y)? RoadTo(Building building) =>
            Paths.RoadBeside(scene.Map, building.X, building.Y, building.Size, Paths.RoadNetworks(scene.Map)) ?? Paths.RoadNear(scene.Map, building.X, building.Y, building.Size);

        public bool Employs(Figure figure) => Obelisk.OfType(_city.Building(figure.Target).Type) != null;

        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        public bool Move(Figure figure, int walkingImage)
        {
            var building = _city.Building(figure.Target);
            var obelisk  = Obelisk.OfType(building.Type)!;
            if (figure.Action == Going)
            {
                if (walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else (figure.Action, figure.Wait, figure.Frame) = (Working, 0, 0);
                return true;
            }
            if (figure.Action != Working) return false;
            if (figure.Wait > 0 && --figure.Wait == 0) Finish(building, obelisk);
            if (figure.Wait > 0) return true;

            if (building.Stage < Obelisk.Carved && WorkerFor(building) == figure.Type && WorkerOf(building) == null)
            {
                figure.Wait     = obelisk.TimeFor(obelisk.TaskAt(building.Stage));
                figure.IsHidden = true; // the scaffold shows him
                return true;
            }
            figure.IsHidden = false;
            return false;
        }

        private void Finish(Building building, Obelisk obelisk)
        {
            building.Stage = (byte)obelisk.AfterTask(building.Stage);
            Show(building, obelisk);
            if (building.Stage == Obelisk.Carved) Finished?.Invoke("obelisk");
        }

        private void Show(Building building, Obelisk obelisk)
        {
            scene.Map.ShowSite(building.Level, obelisk.FileAt(building.Stage));
            scene.Show(building, GameImage.OfSite(building.Level));
        }

        /// <summary>The one on the scaffold, seen from the cell on the left of the obelisk.</summary>
        public ScaffoldWorker? OnScaffold()
        {
            if (UnderWay is not { } building || WorkerOf(building) is not { } figure) return null;
            var obelisk = Obelisk.OfType(building.Type)!;
            int task    = obelisk.TaskAt(building.Stage), step = obelisk.TimeFor(task) - figure.Wait;
            return ScaffoldWorker.At(building, figure, obelisk.PlaceIn(task, step), obelisk.SideOf(task), step);
        }
    }
}
