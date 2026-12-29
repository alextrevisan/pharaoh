using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the royal tombs. Each room takes three workers, one after the other: a mason digs it, and two artisans
    /// plaster and paint it. Each of them takes lamps, which peasants bring from the storage yards.
    /// </summary>
    internal class RoyalTombs(CityScene scene, Walking walking, Sleds sleds) : IMonumentWorks
    {
        public const int Artisan = 108;
        public const FigureAction GoingHome = (FigureAction)13;
        private const FigureAction Going = (FigureAction)9, Crossing = (FigureAction)7, Digging = (FigureAction)11, Decorating = (FigureAction)12, Leaving = (FigureAction)15;
        private const int WalkingImage = 22499, DecoratingImage = 22698, DecoratingFrames = 6;
        private const int MostPerGuild = 4;

        // How far from a tomb the cliff changes its shape.
        private const int Margin = 2;
        private readonly SavedCity _city = scene.City;

        /// <summary>One is ready, with all that the dead need.</summary>
        public event Action<string>? Finished;

        // ---- The buildings.

        public IEnumerable<Building> All => _city.Buildings().Where(b => b.Level == 0 && !b.IsInherited && RoyalTomb.OfType(b.Type) != null);
        public static RoyalTomb PlanOf(Building part) => RoyalTomb.OfType(part.Type)!;
        /// <summary>The first part of the one that a part belongs to.</summary>
        public Building WholeOf(Building part) => _city.Building(part.Id - part.Level);
        private Building[] RoomsOf(Building whole) => PartsOf(whole).Take(PlanOf(whole).Rooms).ToArray();
        private IEnumerable<Building> PartsOf(Building whole) => Enumerable.Range(whole.Id, PlanOf(whole).Parts.Count).Select(_city.Building);
        private (int X, int Y)[] GroundOf(Building whole) => PartsOf(whole).SelectMany(CityScene.SquareFrom).ToArray();

        public int NumberOf(Building whole) => PlanOf(whole).Number;
        public int PointsOf(Building whole) => PlanOf(whole).Points;
        public static bool IsDone(Building whole) => whole.IsTombFinished;
        public int ProgressOf(Building whole) => RoomsOf(whole).Sum(room => (int)room.RoomStage) * 100 / (PlanOf(whole).Rooms * (int)RoomStage.Ready);

        public bool Has(int type) => RoyalTomb.OfType(type) != null;
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part) => scene.CellsOfWhole(part);

        public bool CanBuild(int type) => RoyalTomb.OfType(type) is { } tomb && All.Count(whole => PlanOf(whole) == tomb) < _city.Scenario.Monuments.Count(number => number == tomb.Number);

        /// <summary>Makes the parts of the one that was just put on the map. Nothing else is needed to begin.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var tomb   = RoyalTomb.OfType(type)!;
            var ground = cells.Where(at => (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0 && _city.BuildingAt(at.X, at.Y) == 0).ToArray();
            if (ground.Length != tomb.Parts.Sum(part => part.Size * part.Size)) return true;
            // The rows of cells have no gap, so that their first ones say where the tomb is.
            var (west, north) = (ground.Min(at => at.X) - tomb.Parts.Min(part => part.X), ground.Min(at => at.Y) - tomb.Parts.Min(part => part.Y));
            int place = _city.Scenario.Monuments.Select((monument, i) => (Monument: monument, Place: i)).Where(each => each.Monument == tomb.Number)
                .Select(each => each.Place).ElementAtOrDefault(All.Count(whole => PlanOf(whole) == tomb));

            if (_city.NewBuildings(tomb.Parts.Count) is not { } parts) return true;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var plan = tomb.Parts[i];
                part.Create(tomb.Type, west + plan.X, north + plan.Y, plan.Size, scene.Map);
                part.StartInTomb(i, place, plan, scene.Map.RandomAt(part.X, part.Y) % 5);
                if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                foreach (var at in CityScene.SquareFrom(part)) _city.SetBuildingAt(at.X, at.Y, part.Id);
            }
            ShapeAround(GroundOf(parts[0]));
            return true;
        }

        /// <summary>All the parts go together.</summary>
        public void Remove(Building part)
        {
            var parts = PartsOf(WholeOf(part)).ToArray();
            var cells = GroundOf(parts[0]);
            foreach (var each in parts) scene.Remove(each);
            ShapeAround(cells);
        }

        // ---- How it looks.

        /// <summary>Nobody has a lamp there.</summary>
        public bool IsDark(Building whole) => whole.Lamps == 0 && !WorkersOf(whole).Any();

        /// <summary>Draws again what changed.</summary>
        private void Show(Building whole, bool all = false)
        {
            bool isDark = IsDark(whole);
            foreach (var part in all || IsDone(whole) ? PartsOf(whole) : RoomsOf(whole))
                foreach (var at in CityScene.SquareFrom(part))
                {
                    var (image, edge) = LookOf(scene.Map, part, at, IsDone(whole), isDark);
                    var number = scene.Map.NumberOf(image);
                    if (scene.Map.CellAt(at.X, at.Y) is var cell && (cell.Image != number || cell.Edge != edge)) scene.SetCell(at, cell with { Image = number, Edge = edge });
                }
        }

        /// <summary>Draws the cliff over one that was finished in a mission before.</summary>
        public void ShowInherited(Building whole)
        {
            Show(whole);
            ShapeAround(GroundOf(whole));
        }

        private (GameImage Image, byte Edge) LookOf(CityMap map, Building part, (int X, int Y) at, bool isHidden, bool isDark)
        {
            var plan = PlanOf(part);
            int look = map.RandomAt(at.X, at.Y);
            if (isHidden) return (plan.Parts[part.Level].Kind == TombPart.Entrance ? MonumentPlan.Dirt(look) : Cliffs.ImageAt(map, at.X, at.Y, IsCliff), CityMap.SingleCell);
            return plan.Parts[part.Level].IsRoom && part.RoomStage == RoomStage.Closed ? (plan.Ground(look), CityMap.SingleCell)
                : (plan.ImageOf(part.Level, part.RoomStage, isDark, isFinished: false, look), CityMap.EdgeOf(at.X - part.X, at.Y - part.Y, part.Size));
        }

        /// <summary>The cliff around one ends in walls while it is open, and closes over it at the end.</summary>
        private void ShapeAround((int X, int Y)[] cells)
        {
            for (int y = cells.Min(at => at.Y) - Margin; y <= cells.Max(at => at.Y) + Margin; y++)
                for (int x = cells.Min(at => at.X) - Margin; x <= cells.Max(at => at.X) + Margin; x++)
                    if (Cliffs.Has(scene.Map, x, y) && scene.Map.NumberOf(Cliffs.ImageAt(scene.Map, x, y, IsCliff)) is var number
                        && scene.Map.CellAt(x, y) is var cell && (cell.Image != number || cell.Edge != CityMap.SingleCell))
                        scene.SetCell((x, y), cell with { Image = number, Edge = CityMap.SingleCell });
        }

        private bool IsCliff(int x, int y) => Cliffs.Has(scene.Map, x, y) || _city.BuildingAt(x, y) is not 0 and var id && _city.Building(id) is var part
            && RoyalTomb.OfType(part.Type) is { } plan && plan.Parts[part.Level].Kind != TombPart.Entrance && IsDone(WholeOf(part));

        /// <summary>What the cliff over a finished tomb hides from a cell. False if there is no such tomb, and null if the cell does not draw anything.</summary>
        public static bool IsUnderCliff(SavedCity city, int x, int y, out GameImage? image)
        {
            image = null;
            int id = city.BuildingAt(x, y);
            if (id == 0 || !city.Building(id).InUse) return false;
            var part = city.Building(id);
            if (RoyalTomb.OfType(part.Type) is not { } plan || !city.Building(part.Id - part.Level).IsTombFinished) return false;
            if (x == part.X && y == part.Y + part.Size - 1) image = plan.ImageOf(part.Level, part.RoomStage, isDark: false, isFinished: true, city.Map.RandomAt(x, y));
            return true;
        }

        // ---- What there is to do.

        private IEnumerable<Building> UnderWay => All.Where(whole => !IsDone(whole));

        /// <summary>The road by its way in.</summary>
        public (int X, int Y)? RoadTo(Building whole)
        {
            var plan  = PlanOf(whole);
            var entry = _city.Building(whole.Id + plan.Parts.Select((part, i) => (part.Kind, Place: i)).First(part => part.Kind == TombPart.Entrance).Place);
            return Paths.RoadBeside(scene.Map, entry.X, entry.Y, 1) ?? Paths.RoadNear(scene.Map, entry.X, entry.Y, 1);
        }

        private IEnumerable<Figure> WorkersOf(Building whole) => _city.Figures().Where(f => f.Type is Monuments.Stonemason or Artisan
            && f.Target >= whole.Id && f.Target < whole.Id + PlanOf(whole).Rooms && f.Action is Going or Crossing or Digging or Decorating);

        /// <summary>There are rooms at this stage, whether someone is there or not.</summary>
        public bool HasRooms(Building whole, RoomStage stage) => RoomsOf(whole).Any(room => room.RoomStage == stage);

        private Building? NextRoom(Building whole, RoomStage stage)
        {
            var taken = WorkersOf(whole).Select(f => f.Target).ToHashSet();
            return RoomsOf(whole).Where(room => room.RoomStage == stage && !taken.Contains(room.Id)).FirstOrNull();
        }

        /// <summary>Someone comes out of the guild for a room at this stage, if there are lamps for him.</summary>
        private bool Send(Building guild, int type, int image, RoomStage stage)
        {
            foreach (var each in UnderWay.ToArray())
            {
                var whole = each;
                if (whole.Lamps < RoyalTomb.LampsPerWorker || NextRoom(whole, stage) is not { } room || RoadTo(whole) is not { } road) continue;
                if (sleds.Send(type, guild, road, room.Id, Going, image) is not { } worker) continue;
                whole.Lamps -= RoyalTomb.LampsPerWorker;
                room.RoomWorker = worker.Id;
                Show(whole);
                return true;
            }
            return false;
        }

        public bool Send(Building guild, int type, int image) => type == Monuments.Stonemason && Send(guild, type, image, RoomStage.Digging);

        /// <summary>The artisans of a guild go to plaster if they have clay, or else to paint if they have paint.</summary>
        public void SendArtisans(Building guild)
        {
            if (guild.Type != BuildingCatalog.ArtisansGuild || guild.Workers == 0) return;
            int most = Math.Min(MostPerGuild, guild.Workers * 100 / scene.Models[guild.Type].Employees / 25);
            if (_city.Figures().Count(f => f.Type == Artisan && f.Building == guild.Id) >= most) return;
            if (guild.OtherGoods >= Carts.Load && Send(guild, Artisan, WalkingImage, RoomStage.Plastering)) guild.OtherGoods -= Carts.Load;
            else if (guild.Goods >= Carts.Load && Send(guild, Artisan, WalkingImage, RoomStage.Painting)) guild.Goods -= Carts.Load;
        }

        // ---- Peasants, who bring the lamps.

        private bool IsAwaitingLamps(Building whole) => _city.Figures().Any(f => f.Type == Farming.Peasant && f.Home == whole.Id && f.Action is Monuments.ToYard or Monuments.Hauling or Monuments.Unloading);

        public bool SendPeasant(Building camp)
        {
            foreach (var whole in UnderWay.ToArray())
            {
                if (whole.Lamps >= RoyalTomb.EnoughLamps || ProgressOf(whole) == 100 || IsAwaitingLamps(whole) || RoadTo(whole) is not { } road) continue;
                if (sleds.YardFor(road, BuildingCatalog.Lamps) is not { } yard) continue;
                if (sleds.Send(Farming.Peasant, camp, yard.Road, yard.Id, Monuments.ToYard, Farming.PeasantImage) is not { } leader) continue;
                (leader.Home, leader.Resource) = (whole.Id, BuildingCatalog.Lamps);
                return true;
            }
            return false;
        }

        public bool HasPeasant(Figure peasant) => _city.Building(peasant.Home) is { InUse: true } home && RoyalTomb.OfType(home.Type) != null;

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var whole = _city.Building(peasant.Home);
            switch (peasant.Action)
            {
                case Monuments.ToYard:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (RoadTo(whole) is not { } road || !sleds.Load(peasant, road, BuildingCatalog.Lamps)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Hauling:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else Sleds.GoAcross(peasant, (whole.X, whole.Y), Monuments.Unloading);
                    break;
                case Monuments.Unloading:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else
                    {
                        whole.Lamps += peasant.Amount;
                        _city.DeleteFigure(peasant);
                        Show(whole);
                    }
                    break;
                default: _city.DeleteFigure(peasant); break;
            }
        }

        // ---- Masons and artisans.

        public bool Employs(Figure figure) => _city.Building(figure.Target) is { InUse: true } target && RoyalTomb.OfType(target.Type) != null;

        public void MoveArtisan(Figure artisan)
        {
            if (artisan.Action == GoingHome)
            {
                if (walking.Walk(artisan)) Walking.Animate(artisan, WalkingImage);
                else _city.DeleteFigure(artisan);
            }
            else if (!Employs(artisan) || !Move(artisan, WalkingImage)) sleds.GoHome(artisan, GoingHome);
        }

        public bool Move(Figure figure, int walkingImage)
        {
            var room  = _city.Building(figure.Target);
            var whole = WholeOf(room);
            switch (figure.Action)
            {
                case Going:
                    if (walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                    else Sleds.GoAcross(figure, (room.X + room.Size / 2, room.Y + room.Size / 2), Crossing);
                    return true;
                case Crossing:
                    if (walking.Approach(figure)) Walking.Animate(figure, walkingImage);
                    else (figure.Action, figure.Frame) = (figure.Type == Artisan ? Decorating : Digging, 0);
                    return true;
                case Digging or Decorating:
                    if (figure.Type == Artisan) Walking.Animate(figure, DecoratingImage, DecoratingFrames);
                    else Walking.Animate(figure, Monuments.CarvingImage, Monuments.CarvingFrames);
                    if (room.RoomStage is RoomStage.Digging or RoomStage.Plastering or RoomStage.Painting && --room.RoomWork > 0) return true;
                    if (RoadTo(whole) is { } road) Sleds.GoAcross(figure, road, Leaving);
                    else _city.DeleteFigure(figure);
                    EndWork(room, whole);
                    return true;
                case Leaving:
                    if (!walking.Approach(figure)) return false;
                    Walking.Animate(figure, walkingImage);
                    return true;
                default: return false;
            }
        }

        /// <summary>The room is ready for the next worker, and those after it for the first one.</summary>
        private void EndWork(Building room, Building whole)
        {
            room.RoomWorker = 0;
            if (room.RoomStage < RoomStage.Ready) room.RoomStage++;
            if (room.RoomStage == RoomStage.Painting)
                foreach (int next in PlanOf(whole).Parts[room.Level].Next)
                {
                    var opened = _city.Building(whole.Id + next);
                    opened.RoomStage = RoomStage.Digging;
                }
            if (!TryFinish(whole)) Show(whole);
        }

        /// <summary>Something else was sent for the dead, which may be the last thing that their tombs wait for.</summary>
        public void FinishAll()
        {
            foreach (var whole in UnderWay.ToArray()) TryFinish(whole);
        }

        /// <summary>Something that the dead need is missing again, so that the finished ones open until it comes.</summary>
        public void OpenAll()
        {
            foreach (var each in All.Where(IsDone).ToArray())
            {
                var whole = each;
                whole.IsTombFinished = false;
                Show(whole, all: true);
                ShapeAround(GroundOf(whole));
            }
        }

        /// <summary>The cell is of the first room or of the entrance, which lead into the tomb.</summary>
        public static bool IsWayIn(SavedCity city, Building whole, int x, int y) =>
            city.BuildingAt(x, y) is not 0 and var id && PlanOf(whole) is var plan && id >= whole.Id && id < whole.Id + plan.Parts.Count
            && (id == whole.Id || plan.Parts[id - whole.Id].Kind == TombPart.Entrance);

        private bool TryFinish(Building whole)
        {
            if (ProgressOf(whole) < 100 || !_city.Provisions.AreComplete) return false;
            whole.IsTombFinished = true;
            Show(whole);
            ShapeAround(GroundOf(whole));
            Finished?.Invoke(PlanOf(whole).Message);
            return true;
        }
    }
}
