using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// All the monuments of a city. Each kind has its own works, and here is what they share: which ones may be built, where
    /// the guilds and the camps send people, who takes each of them on and brings them home, and the rating.
    /// </summary>
    internal class Monuments
    {
        /// <summary>With all there is to know about the monuments of a city.</summary>
        public static Monuments Of(CityScene scene, Walking walking, Storage storage)
        {
            var sleds = new Sleds(scene, walking, storage);
            return new Monuments(scene, walking, sleds, new PyramidWorks(scene, walking, sleds),
                [new Obelisks(scene, walking, storage), new SunTemples(scene, walking, storage, sleds), new Mausoleums(scene, walking, storage, sleds), new RoyalTombs(scene, walking, sleds), new AbuSimbelWorks(scene, walking, sleds), new AlexandrianWorks(scene, walking, sleds), new Sphinxes(scene, walking)]);
        }

        /// <param name="others">In the order that people look for something to do, after the pyramids.</param>
        public Monuments(CityScene scene, Walking walking, Sleds sleds, PyramidWorks pyramids, IReadOnlyList<IMonumentWorks> others)
        {
            (_scene, _walking, _sleds, _city, Pyramids) = (scene, walking, sleds, scene.City, pyramids);
            _works = [pyramids, .. others];
            pyramids.Grew += Rate;
        }

        public const int Carpenter = FigureType.Carpenter, Bricklayer = FigureType.Bricklayer, Stonemason = FigureType.Stonemason, Sled = FigureType.Sled, Puller = FigureType.Puller;

        // Of the peasants. The one that leads a sled comes from the camp by itself.
        internal const FigureAction Leaving = (FigureAction)9, ToYard = (FigureAction)15, ToSite = (FigureAction)17, Hauling = (FigureAction)18,
            Unloading = (FigureAction)20, Crossing = (FigureAction)21, Leveling = (FigureAction)22, PeasantGoingHome = (FigureAction)10;
        internal const FigureAction Pulling = (FigureAction)8;
        private const FigureAction CarpenterGoingHome = (FigureAction)11;

        private const int MostPerGuild = 4;

        internal const int LevelingImage = 6709, LevelingFrames = 13;
        internal const int CarpenterImage = 7929, BuildingImage = 8033, BuildingFrames = 7, StonemasonImage = 8169, CarvingImage = 8273, CarvingFrames = 7, WaitingMasonImage = 8409;

        private readonly CityScene _scene;
        private readonly Walking _walking;
        private readonly Sleds _sleds;
        private readonly SavedCity _city;
        private readonly IMonumentWorks[] _works;

        /// <summary>The works on pyramids and mastabas.</summary>
        public PyramidWorks Pyramids { get; }
        public IReadOnlyList<IMonumentWorks> Works => _works;
        private IMonumentWorks? WorksOn(int type) => _works.FirstOrDefault(each => each.Has(type));

        /// <summary>There may be another of this type, or it is not a monument.</summary>
        public bool Allows(int type) => WorksOn(type)?.CanBuild(type) != false;

        /// <summary>Makes a monument that was just marked on the map. False if it is something else, or is made like any other building.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells) => WorksOn(type)?.Build(type, cells) == true;

        /// <summary>The part goes, with all the others if they go together. False if it is not a part of a monument.</summary>
        public bool Remove(Building part)
        {
            if (WorksOn(part.Type) is not { } site) return false;
            site.Remove(part);
            return true;
        }

        /// <summary>The rating of the monuments may change without this building.</summary>
        public bool Counts(Building gone) => gone.Type is BuildingCatalog.Monument or Sphinx.Type || Obelisk.OfType(gone.Type) != null
            || _works.Any(each => each.All.Any(whole => whole.Type == gone.Type));

        /// <summary>All the cells of the monument that is there, with its way in and its causeway, or null.</summary>
        public IReadOnlyCollection<(int X, int Y)>? CellsAt(int x, int y)
        {
            if (_city.BuildingAt(x, y) is not (not 0 and var id)) return null;
            var part = _city.Building(id);
            return WorksOn(part.Type)?.CellsOf(part);
        }

        // ---- Peasants.

        /// <summary>A camp has a peasant to spare, who goes to the first monument with something to do.</summary>
        public void SendPeasant(Building camp)
        {
            foreach (var each in _works)
                if (each.SendPeasant(camp)) return;
        }

        /// <summary>The peasant works for a monument, and not for a farm.</summary>
        public bool Employs(Figure peasant) => !BuildingCatalog.IsFarm(_city.Building(peasant.Target).Type);

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            if (peasant.Action == PeasantGoingHome)
            {
                if (_walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                else _city.FigureStore.Delete(peasant);
                return;
            }
            if (_works.FirstOrDefault(each => each.HasPeasant(peasant)) is { } site) site.MovePeasant(peasant, isNeededInFarms);
            else _city.FigureStore.Delete(peasant);
        }

        // ---- The guilds.

        /// <summary>The guild sends someone if there is a monument for them.</summary>
        public void Send(Building guild)
        {
            if (guild.Type is not (BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild or BuildingCatalog.CarpentersGuild)) return;
            int staff = guild.Workers * 100 / _scene.Models[guild.Type].Employees;
            int team  = staff >= 100 ? MostPerGuild : staff >= 75 ? 3 : staff >= 50 ? 2 : staff >= 25 ? 1 : 0;
            if (guild.Type == BuildingCatalog.CarpentersGuild)
            {
                if (guild.Workers > 0 && SentBy(guild, Carpenter) is var before && before < Math.Max(1, team)) SendCarpenter(guild, before);
                return;
            }
            var crew = Crew.OfGuild(guild.Type);
            for (int sent = SentBy(guild, crew.Figure); sent < team && SendLayer(guild, crew); sent++) { }
        }

        private bool SendLayer(Building guild, Crew crew) => _works.Any(each => each.Send(guild, crew.Figure, crew.Image));

        private int SentBy(Building guild, int type) => _city.Figures().Count(f => f.Type == type && f.Building == guild.Id);

        /// <summary>All the work done in the guild goes with him, and a load of wood.</summary>
        private void SendCarpenter(Building guild, int before)
        {
            if (guild.Progress < Industry.WorkshopProgress || guild.Goods < Carts.Load) return;
            // One who found no way is already gone.
            if (!_works.Any(each => each.Send(guild, Carpenter, CarpenterImage)) || SentBy(guild, Carpenter) == before) return;
            guild.Progress = 0;
            guild.Goods   -= Carts.Load;
        }

        public void MoveLayer(Figure layer)
        {
            var crew = Crew.Of(layer.Type);
            Move(layer, crew.Image, crew.GoingHome);
        }

        public void MoveCarpenter(Figure carpenter) => Move(carpenter, CarpenterImage, CarpenterGoingHome);

        /// <summary>One step of someone from a guild, who goes back when the monument has no more use for him.</summary>
        private void Move(Figure figure, int walkingImage, FigureAction goingHome)
        {
            if (figure.Action == goingHome)
            {
                if (_walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                else _city.FigureStore.Delete(figure);
            }
            else if (_works.FirstOrDefault(each => each.Employs(figure)) is not { } site) _city.FigureStore.Delete(figure);
            else if (!site.Move(figure, walkingImage)) _sleds.GoHome(figure, goingHome);
        }

        // ---- The rating.

        private IEnumerable<(int Number, int Points, int Progress, Building Whole)> Begun()
        {
            foreach (var each in _works)
                foreach (var whole in each.All) yield return (each.NumberOf(whole), each.PointsOf(whole), each.ProgressOf(whole), whole);
        }

        /// <summary>How far each monument that the scenario asks for has come.</summary>
        internal IReadOnlyList<MonumentStanding> Standing()
        {
            var begun = Begun().ToList();
            var all   = new List<MonumentStanding>();
            foreach (int number in _city.Scenario.Monuments)
            {
                int at = begun.FindIndex(each => each.Number == number);
                all.Add(at < 0 ? new MonumentStanding(number, null, default) : new MonumentStanding(number, begun[at].Progress, (begun[at].Whole.X, begun[at].Whole.Y)));
                if (at >= 0) begun.RemoveAt(at);
            }
            return all;
        }

        /// <summary>Each monument counts for as much as is done of it, and what was sent to the tombs counts too.</summary>
        internal void Rate()
        {
            var begun    = Begun().ToArray();
            int points   = _city.Provisions.Points + begun.Sum(each => each.Points * each.Progress / 100);
            double value = 6.32 * Math.Sqrt(points) + 0.5 - (begun.Any(each => each.Progress < 100) ? 1 : 0);
            _city.Ratings.Monument = Math.Clamp((int)value, 0, 100);
        }
    }
}
