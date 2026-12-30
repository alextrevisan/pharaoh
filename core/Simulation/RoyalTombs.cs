using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on the royal tombs. Each room takes three workers, one after the other: a mason digs it, and two artisans
    /// plaster and paint it. Each of them takes lamps, which peasants bring from the storage yards.
    /// </summary>
    internal class RoyalTombs(CityScene scene, Walking walking, Sleds sleds) : MultiPartWorks(scene, walking)
    {
        public const int Artisan = FigureType.Artisan;
        public const FigureAction GoingHome = (FigureAction)13;
        private const FigureAction Going = (FigureAction)9, Crossing = (FigureAction)7, Digging = (FigureAction)11, Decorating = (FigureAction)12, Leaving = (FigureAction)15;
        private const int WalkingImage = 22499, DecoratingImage = 22698, DecoratingFrames = 6;
        private const int MostPerGuild = 4;

        // How far from a tomb the cliff changes its shape.
        private const int Margin = 2;

        // ---- The buildings.

        public override IEnumerable<Building> All => City.Buildings().Where(b => b.Level == 0 && !b.IsInherited && RoyalTomb.OfType(b.Type) != null);
        public static RoyalTomb PlanOf(Building part) => RoyalTomb.OfType(part.Type)!;
        private IEnumerable<Building> RoomsOf(Building whole) => Enumerable.Range(whole.Id, PlanOf(whole).Rooms).Select(City.Building);
        protected override int CountOf(Building whole) => PlanOf(whole).Parts.Count;
        private (int X, int Y)[] SquaresOf(Building whole) => PartsOf(whole).SelectMany(part => part.Cells()).ToArray();

        public override int NumberOf(Building whole) => PlanOf(whole).Number;
        public override int PointsOf(Building whole) => PlanOf(whole).Points;
        public static bool IsDone(Building whole) => whole.IsTombFinished;
        public override int ProgressOf(Building whole) => RoomsOf(whole).Sum(room => (int)room.RoomStage) * 100 / (PlanOf(whole).Rooms * (int)RoomStage.Ready);

        public override bool Has(int type) => RoyalTomb.OfType(type) != null;

        public override bool CanBuild(int type) => RoyalTomb.OfType(type) is { } tomb && All.Count(whole => PlanOf(whole) == tomb) < City.Scenario.Monuments.Count(number => number == tomb.Number);

        /// <summary>Makes the parts of the one that was just put on the map. Nothing else is needed to begin.</summary>
        public override bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var tomb   = RoyalTomb.OfType(type)!;
            var places = tomb.Parts.Select(part => (part.X, part.Y, part.Size)).ToArray();
            if (CornerOf(GroundOf(cells, Terrain.Building, Terrain.Building), places) is not { } corner) return true;
            int place = City.Scenario.Monuments.Select((monument, i) => (Monument: monument, Place: i)).Where(each => each.Monument == tomb.Number)
                .Select(each => each.Place).ElementAtOrDefault(All.Count(whole => PlanOf(whole) == tomb));
            if (CreateParts(tomb.Type, corner, places, (part, i) => part.StartInTomb(i, place, tomb.Parts[i], Scene.Map.RandomAt(part.X, part.Y) % 5)) is { } parts) ShapeAround(SquaresOf(parts[0]));
            return true;
        }

        public override void Remove(Building part)
        {
            var cells = SquaresOf(WholeOf(part));
            base.Remove(part);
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
                foreach (var at in part.Cells())
                {
                    var (image, edge) = LookOf(Scene.Map, part, at, IsDone(whole), isDark);
                    var number = Scene.Map.NumberOf(image);
                    if (Scene.Map.CellAt(at.X, at.Y) is var cell && (cell.Image != number || cell.Edge != edge)) Scene.SetCell(at, cell with { Image = number, Edge = edge });
                }
        }

        /// <summary>Draws the cliff over one that was finished in a mission before.</summary>
        public void ShowInherited(Building whole)
        {
            Show(whole);
            ShapeAround(SquaresOf(whole));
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
                    if (Cliffs.Has(Scene.Map, x, y) && Scene.Map.NumberOf(Cliffs.ImageAt(Scene.Map, x, y, IsCliff)) is var number
                        && Scene.Map.CellAt(x, y) is var cell && (cell.Image != number || cell.Edge != CityMap.SingleCell))
                        Scene.SetCell((x, y), cell with { Image = number, Edge = CityMap.SingleCell });
        }

        private bool IsCliff(int x, int y) => Cliffs.Has(Scene.Map, x, y) || City.BuildingAt(x, y) is not 0 and var id && City.Building(id) is var part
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
            var entry = City.Building(whole.Id + plan.Parts.Select((part, i) => (part.Kind, Place: i)).First(part => part.Kind == TombPart.Entrance).Place);
            return Paths.RoadBeside(Scene.Map, entry.X, entry.Y, 1) ?? Paths.RoadNear(Scene.Map, entry.X, entry.Y, 1);
        }

        private IEnumerable<Figure> WorkersOf(Building whole) => City.Figures().Where(f => f.Type is Monuments.Stonemason or Artisan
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

        public override bool Send(Building guild, int type, int image) => type == Monuments.Stonemason && Send(guild, type, image, RoomStage.Digging);

        /// <summary>The artisans of a guild go to plaster if they have clay, or else to paint if they have paint.</summary>
        public void SendArtisans(Building guild)
        {
            if (guild.Type != BuildingCatalog.ArtisansGuild || guild.Workers == 0) return;
            int most = Math.Min(MostPerGuild, guild.Workers * 100 / Scene.Models[guild.Type].Employees / 25);
            if (City.Figures().Count(f => f.Type == Artisan && f.Building == guild.Id) >= most) return;
            if (guild.OtherGoods >= Carts.Load && Send(guild, Artisan, WalkingImage, RoomStage.Plastering)) guild.OtherGoods -= Carts.Load;
            else if (guild.Goods >= Carts.Load && Send(guild, Artisan, WalkingImage, RoomStage.Painting)) guild.Goods -= Carts.Load;
        }

        // ---- Peasants, who bring the lamps.

        private bool IsAwaitingLamps(Building whole) => City.Figures().Any(f => f.Type == Farming.Peasant && f.Home == whole.Id && f.Action is Monuments.ToYard or Monuments.Hauling or Monuments.Unloading);

        public override bool SendPeasant(Building camp)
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

        public override bool HasPeasant(Figure peasant) => City.Building(peasant.Home) is { InUse: true } home && RoyalTomb.OfType(home.Type) != null;

        public override void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            var whole = City.Building(peasant.Home);
            switch (peasant.Action)
            {
                case Monuments.ToYard:
                    if (Walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (RoadTo(whole) is not { } road || !sleds.Load(peasant, road, BuildingCatalog.Lamps)) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Hauling:
                    if (Walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else Sleds.GoAcross(peasant, (whole.X, whole.Y), Monuments.Unloading);
                    break;
                case Monuments.Unloading:
                    if (Walking.Approach(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else
                    {
                        whole.Lamps += peasant.Amount;
                        City.FigureStore.Delete(peasant);
                        Show(whole);
                    }
                    break;
                default: City.FigureStore.Delete(peasant); break;
            }
        }

        // ---- Masons and artisans.

        public override bool Employs(Figure figure) => City.Building(figure.Target) is { InUse: true } target && RoyalTomb.OfType(target.Type) != null;

        public void MoveArtisan(Figure artisan)
        {
            if (artisan.Action == GoingHome)
            {
                if (Walking.Walk(artisan)) Walking.Animate(artisan, WalkingImage);
                else City.FigureStore.Delete(artisan);
            }
            else if (!Employs(artisan) || !Move(artisan, WalkingImage)) sleds.GoHome(artisan, GoingHome);
        }

        public override bool Move(Figure figure, int walkingImage)
        {
            var room  = City.Building(figure.Target);
            var whole = WholeOf(room);
            switch (figure.Action)
            {
                case Going:
                    if (Walking.Walk(figure)) Walking.Animate(figure, walkingImage);
                    else Sleds.GoAcross(figure, (room.X + room.Size / 2, room.Y + room.Size / 2), Crossing);
                    return true;
                case Crossing:
                    if (Walking.Approach(figure)) Walking.Animate(figure, walkingImage);
                    else (figure.Action, figure.Frame) = (figure.Type == Artisan ? Decorating : Digging, 0);
                    return true;
                case Digging or Decorating:
                    if (figure.Type == Artisan) Walking.Animate(figure, DecoratingImage, DecoratingFrames);
                    else Walking.Animate(figure, Monuments.CarvingImage, Monuments.CarvingFrames);
                    if (room.RoomStage is RoomStage.Digging or RoomStage.Plastering or RoomStage.Painting && --room.RoomWork > 0) return true;
                    if (RoadTo(whole) is { } road) Sleds.GoAcross(figure, road, Leaving);
                    else City.FigureStore.Delete(figure);
                    EndWork(room, whole);
                    return true;
                case Leaving:
                    if (!Walking.Approach(figure)) return false;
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
                    var opened = City.Building(whole.Id + next);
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
                ShapeAround(SquaresOf(whole));
            }
        }

        /// <summary>The cell is of the first room or of the entrance, which lead into the tomb.</summary>
        public static bool IsWayIn(SavedCity city, Building whole, int x, int y) =>
            city.BuildingAt(x, y) is not 0 and var id && PlanOf(whole) is var plan && id >= whole.Id && id < whole.Id + plan.Parts.Count
            && (id == whole.Id || plan.Parts[id - whole.Id].Kind == TombPart.Entrance);

        private bool TryFinish(Building whole)
        {
            if (ProgressOf(whole) < 100 || !City.Provisions.AreComplete) return false;
            whole.IsTombFinished = true;
            Show(whole);
            ShapeAround(SquaresOf(whole));
            Finish(PlanOf(whole).Message);
            return true;
        }
    }
}
