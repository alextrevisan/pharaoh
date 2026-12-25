using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Mastabas. Peasants from the work camps level the site and pull sleds of bricks from the storage yards;
    /// bricklayers from the guilds wait on the parts and lay them, one layer of the whole mastaba at a time. What is
    /// stored, and how much brick it takes, were measured in the original.
    /// </summary>
    internal class Monuments(CityScene scene, Walking walking, Storage storage)
    {
        public const int Bricklayer = 80, Sled = 86, Puller = 96;

        // Of the peasants. The one that leads a sled comes from the camp by itself.
        private const FigureAction Leaving = (FigureAction)9, ToYard = (FigureAction)15, ToSite = (FigureAction)17, Hauling = (FigureAction)18,
            Unloading = (FigureAction)20, Crossing = (FigureAction)21, Leveling = (FigureAction)22;
        // Of the bricklayers, who also leave.
        private const FigureAction Climbing = (FigureAction)7, ToWork = (FigureAction)8, Choosing = (FigureAction)10, Expecting = (FigureAction)11, Laying = (FigureAction)12,
            GoingHome = (FigureAction)14;

        private const byte LevelingStage = 4, AllCells = 15;
        private const int Bricks = Permissions.Bricks, BricksPerBlock = 200, BricksPerSled = 400, Pullers = 5, BlocksPerSled = BricksPerSled / BricksPerBlock;
        private const int BricklayersPerGuild = 4;
        private const int StepsToLevel = 60, StepsToLay = 110;

        private const int LevelingImage = 6709, LevelingFrames = 13, PullingImage = 7037, OtherPullingImage = 7133, SledImage = 9087;
        private const int BricklayerImage = 6099, LayingImage = 6203, LayingFrames = 23, ExpectingImage = 6387, ExpectingFrames = 10;

        private readonly SavedCity _city = scene.City;

        public event Action? Finished;

        /// <summary>Makes the parts of a mastaba that was just marked on the map.</summary>
        public void Build(Mastaba mastaba, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var site = cells.Where(at => TerrainAt(at) == Terrain.Building).ToArray();
            if (site.Length != mastaba.Columns * mastaba.Rows) return;
            var (west, north) = (site.Min(at => at.X), site.Min(at => at.Y));

            if (_city.NewBuildings(mastaba.Parts.Count) is not { } parts) return;

            Building? last = null;
            for (int i = 0; i < mastaba.Parts.Count; i++)
            {
                var part = parts[i];
                part.Create(BuildingCatalog.Monument, west + mastaba.Parts[i].X, north + mastaba.Parts[i].Y, Mastaba.PartSize, scene.Map);
                part.StartPart(mastaba.Size, i, LevelingStage);
                if (last is { } previous)
                {
                    part.Previous = previous.Id;
                    previous.Next = part.Id;
                }
                else
                {
                    part.BlocksLeft = mastaba.Blocks;
                }
                last = part;
                foreach (var (x, y) in CityScene.SquareFrom(part)) _city.SetBuildingAt(x, y, part.Id);
            }

            foreach (var (x, y) in cells.Where(at => TerrainAt(at) == (Terrain.Building | Terrain.Road)))
            {
                if (_city.NewBuilding() is not { } entry) return;
                entry.Create(BuildingCatalog.MonumentEntry, x, y, 1, scene.Map);
                entry.Site = parts[0].Id;
                _city.SetBuildingAt(x, y, entry.Id);
            }

            // The roads around the planks may have been redrawn too.
            Terrain TerrainAt((int X, int Y) at) => scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road);
        }

        /// <summary>The scenario asks for one more like it than there are.</summary>
        public bool CanBuild(Mastaba mastaba) =>
            Doors().Count(door => door.MonumentSize == mastaba.Size) < _city.Scenario.Monuments.Count(monument => monument == mastaba.Number);

        private static Mastaba PlanOf(Building door) => Mastaba.OfSize(door.MonumentSize) ?? Mastaba.Small;

        // The first part of each one, which has the door and stands for the whole.
        private IEnumerable<Building> Doors() => _city.Buildings().Where(b => b is { Type: BuildingCatalog.Monument, Level: 0 } && Mastaba.OfSize(b.MonumentSize) != null);

        private List<Building> PartsOf(Building door)
        {
            var parts = new List<Building> { door };
            for (int id = door.Next; id != 0 && parts.Count < PlanOf(door).Parts.Count; id = parts[^1].Next)
            {
                if (_city.Building(id) is not { InUse: true, Type: BuildingCatalog.Monument } part) break;
                parts.Add(part);
            }
            return parts;
        }

        /// <summary>The part with the door, given any other or the way in.</summary>
        public Building DoorOf(Building part)
        {
            if (part.Type == BuildingCatalog.MonumentEntry)
                foreach (var door in Doors())
                    if (EntryOf(door) == (part.X, part.Y)) return door;
            for (int i = PlanOf(part).Parts.Count; i > 0 && part.Level != 0 && part.Previous != 0; i--) part = _city.Building(part.Previous);
            return part;
        }

        /// <summary>The monument someone works for, or null if it is gone.</summary>
        private Building? DoorFor(int id) => id != 0 && _city.Building(id) is { InUse: true, Type: BuildingCatalog.Monument } part ? DoorOf(part) : null;

        public bool IsBeingLeveled(Building door) => PartsOf(door).Any(part => part.Stage > 1);

        /// <summary>Where people come into the site.</summary>
        private (int X, int Y)? EntryOf(Building door)
        {
            var plan = PlanOf(door);
            var (west, north) = (door.X - plan.Handle.X, door.Y - plan.Handle.Y);
            foreach (var b in _city.Buildings())
                if (b.Type == BuildingCatalog.MonumentEntry && b.X >= west - 1 && b.X <= west + plan.Columns && b.Y >= north - 1 && b.Y <= north + plan.Rows)
                    return (b.X, b.Y);
            return null;
        }

        private IEnumerable<Figure> PeasantsOf(Building door) =>
            _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == door.Id && f.Action is ToYard or ToSite or Hauling or Unloading or Crossing or Leveling);

        // The part a bricklayer works on is its target.
        private IEnumerable<Figure> BricklayersOf(Building door) => _city.Figures().Where(f => f.Type == Bricklayer && DoorFor(f.Target)?.Id == door.Id);

        private static bool HasPart(Figure bricklayer) => bricklayer.Action is Climbing or Expecting or Laying;

        /// <summary>A camp has a peasant to spare, who levels the ground or goes for bricks.</summary>
        public void SendPeasant(Building camp)
        {
            foreach (var door in Doors().Where(door => door.BlocksLeft > 0).ToArray())
            {
                if (EntryOf(door) is not { } entry) continue;
                var others = PeasantsOf(door).ToArray();
                if (IsBeingLeveled(door))
                {
                    if (PartsOf(door).Sum(part => CityScene.SquareFrom(part).Length - System.Numerics.BitOperations.PopCount(part.ReadyCells)) <= others.Length) continue;
                    if (Start(ToSite, entry) is { } peasant) peasant.Target = door.Id;
                    return;
                }

                int waiting = BricklayersOf(door).Count(f => f.Action == Expecting);
                if (others.Length * BlocksPerSled >= waiting || YardFor(entry) is not { } yard) continue;
                if (Start(ToYard, yard.Road) is { } leader) leader.Target = yard.Id;
                return;

                Figure? Start(FigureAction action, (int X, int Y) to)
                {
                    if (walking.Appear(Farming.Peasant, camp.Road, action) is not { } figure) return null;
                    figure.Building = camp.Id;
                    figure.Home     = door.Id;
                    figure.Image    = Farming.PeasantImage;
                    if (walking.Head(figure, to)) return figure;
                    _city.DeleteFigure(figure);
                    return null;
                }
            }
        }

        /// <summary>The closest storage yard that can fill a sled.</summary>
        private Building? YardFor((int X, int Y) entry)
        {
            var yards = _city.Buildings().Where(b => b is { Type: BuildingCatalog.StorageYard, HasRoad: true } && storage.StockOf(b, Bricks) >= BricksPerSled).ToArray();
            return yards.Length == 0 ? null : yards.MinBy(yard => Math.Abs(yard.X - entry.X) + Math.Abs(yard.Y - entry.Y));
        }

        /// <summary>The peasant works for a monument, and not for a farm.</summary>
        public bool Employs(Figure peasant) => !BuildingCatalog.IsFarm(_city.Building(peasant.Target).Type);

        public void MovePeasant(Figure peasant)
        {
            if (peasant.Action == Choosing) // on the way home
            {
                if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                else _city.DeleteFigure(peasant);
                return;
            }
            if (DoorFor(peasant.Home) is not { } door || EntryOf(door) is not { } entry)
            {
                _city.DeleteFigure(peasant);
                return;
            }
            switch (peasant.Action)
            {
                case ToSite:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (CellToLevel(door) is { } cell) GoAcross(peasant, cell, Crossing);
                    else GoHome(peasant);
                    break;
                case Crossing:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else
                    {
                        peasant.Action = Leveling;
                        peasant.Wait   = StepsToLevel;
                        peasant.Frame  = 0;
                    }
                    break;
                case Leveling:
                    Walking.Animate(peasant, LevelingImage, LevelingFrames);
                    if (--peasant.Wait > 0) break;
                    Level(door, peasant.Destination);
                    GoAcross(peasant, entry, Leaving);
                    break;
                case Leaving:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else GoHome(peasant);
                    break;
                case ToYard:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (!Load(peasant, entry)) GoHome(peasant);
                    break;
                case Hauling:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, PullingImage);
                    else if (door.BlocksLeft == 0) _city.DeleteFigure(peasant);
                    else if (Waiting(door) is { } first) GoAcross(peasant, first.At, Unloading);
                    break;
                case Unloading:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, PullingImage);
                    else Unload(peasant, door);
                    break;
                default: _city.DeleteFigure(peasant); break;
            }
        }

        private static void GoAcross(Figure figure, (int X, int Y) to, FigureAction action)
        {
            figure.Action = action;
            Walking.Aim(figure, to);
        }

        private void GoHome(Figure figure)
        {
            var home = _city.Building(figure.Building);
            figure.Action = figure.Type == Bricklayer ? GoingHome : Choosing;
            if (!home.InUse || !home.HasRoad || !walking.Head(figure, home.Road)) _city.DeleteFigure(figure);
        }

        /// <summary>The first cell that nobody has leveled nor is about to.</summary>
        private (int X, int Y)? CellToLevel(Building door)
        {
            var taken = PeasantsOf(door).Where(f => f.Action is Crossing or Leveling).Select(f => f.Destination).ToHashSet();
            foreach (var part in PartsOf(door))
            {
                var cells = CityScene.SquareFrom(part);
                for (int i = 0; i < cells.Length; i++)
                    if ((part.ReadyCells & 1 << i) == 0 && !taken.Contains(cells[i])) return cells[i];
            }
            return null;
        }

        private void Level(Building door, (int X, int Y) at)
        {
            var parts = PartsOf(door);
            foreach (var each in parts)
            {
                var part = each;
                int cell = Array.IndexOf(CityScene.SquareFrom(part), at);
                if (cell < 0) continue;
                part.ReadyCells |= (byte)(1 << cell);
                Draw(at, Mastaba.Dirt(scene.Map.RandomAt(at.X, at.Y)), Terrain.OpenSite);
            }
            if (parts.Any(part => part.ReadyCells != AllCells)) return;

            var plan = PlanOf(door);
            var (west, north) = (door.X - plan.Handle.X, door.Y - plan.Handle.Y);
            foreach (var each in parts)
            {
                var part = each;
                part.Stage = 0;
                foreach (var (x, y) in CityScene.SquareFrom(part)) Draw((x, y), plan.Base(x - west, y - north, scene.Map.RandomAt(x, y)));
            }
        }

        private void Draw((int X, int Y) at, GameImage image, Terrain stage = 0) =>
            scene.SetCell(at, new CityCell(scene.Map.NumberOf(image), CityMap.SingleCell, Terrain.Building | stage));

        /// <summary>Five more peasants show up at the yard to pull the sled. False if the bricks are gone.</summary>
        private bool Load(Figure leader, (int X, int Y) entry)
        {
            var yard = _city.Building(leader.Target);
            if (yard is not { InUse: true, Type: BuildingCatalog.StorageYard } || storage.StockOf(yard, Bricks) < BricksPerSled) return false;
            if (!walking.Head(leader, entry)) return false;
            leader.Amount = storage.Take(yard, Bricks, BricksPerSled);
            leader.Action = Hauling;
            int ahead = leader.Id;
            for (int i = 0; i <= Pullers && walking.Appear(i < Pullers ? Puller : Sled, leader.At, ToWork) is { } figure; i++)
            {
                figure.Follows  = ahead;
                figure.Resource = i < Pullers ? (byte)0 : (byte)Bricks;
                ahead = figure.Id;
                Pull(figure);
            }
            return true;
        }

        private static void Pull(Figure figure)
        {
            if (figure.Type == Sled) figure.Image = SledImage + figure.Direction;
            else Walking.Animate(figure, figure.Id % 2 == 0 ? PullingImage : OtherPullingImage);
        }

        /// <summary>Those who pull go where the one ahead just was, and the sled behind them.</summary>
        public void Follow(Figure figure)
        {
            var ahead = _city.Figure(figure.Follows);
            if (!ahead.InUse || ahead.Type is not (Farming.Peasant or Puller)) _city.DeleteFigure(figure);
            else if (walking.Trail(figure, ahead.Previous)) Pull(figure);
        }

        /// <summary>The bricklayer that expects bricks on the first of the parts.</summary>
        private Figure? Waiting(Building door)
        {
            var waiting = BricklayersOf(door).Where(f => f.Action == Expecting).ToArray();
            return waiting.Length == 0 ? null : waiting.MinBy(f => _city.Building(f.Target).Level);
        }

        /// <summary>Gives a block to each bricklayer that waits, and stays until there are no more.</summary>
        private void Unload(Figure leader, Building door)
        {
            while (leader.Amount >= BricksPerBlock && Waiting(door) is { } bricklayer)
            {
                leader.Amount    -= BricksPerBlock;
                bricklayer.Action = Laying;
                bricklayer.Wait   = StepsToLay;
                bricklayer.Frame  = 0;
            }
            if (leader.Amount < BricksPerBlock || door.BlocksLeft == 0) _city.DeleteFigure(leader);
        }

        /// <summary>The guild sends a bricklayer if there is a monument for one.</summary>
        public void Send(Building guild)
        {
            if (guild.Type != BuildingCatalog.BricklayersGuild) return;
            int staff = guild.Workers * 100 / scene.Models[guild.Type].Employees;
            int team  = staff >= 100 ? BricklayersPerGuild : staff >= 75 ? 3 : staff >= 50 ? 2 : staff >= 25 ? 1 : 0;
            for (int sent = _city.Figures().Count(f => f.Type == Bricklayer && f.Building == guild.Id); sent < team && SendBricklayer(guild); sent++) { }
        }

        private bool SendBricklayer(Building guild)
        {
            foreach (var door in Doors().ToArray())
            {
                if (IsBeingLeveled(door) || door.BlocksLeft <= BricklayersOf(door).Count() || EntryOf(door) is not { } entry) continue;
                if (walking.Appear(Bricklayer, guild.Road, ToWork) is not { } bricklayer) return false;
                bricklayer.Building = guild.Id;
                bricklayer.Target   = door.Id;
                bricklayer.Image    = BricklayerImage;
                if (!walking.Head(bricklayer, entry)) _city.DeleteFigure(bricklayer);
                return true;
            }
            return false;
        }

        public void MoveBricklayer(Figure bricklayer)
        {
            if (bricklayer.Action == GoingHome)
            {
                if (walking.Walk(bricklayer)) Walking.Animate(bricklayer, BricklayerImage);
                else _city.DeleteFigure(bricklayer);
                return;
            }
            if (DoorFor(bricklayer.Target) is not { } door || EntryOf(door) is not { } entry)
            {
                _city.DeleteFigure(bricklayer);
                return;
            }
            switch (bricklayer.Action)
            {
                case ToWork:
                    if (walking.Walk(bricklayer)) Walking.Animate(bricklayer, BricklayerImage);
                    else bricklayer.Action = Choosing;
                    break;
                case Choosing:
                    if (door.BlocksLeft <= BricklayersOf(door).Count(HasPart)) GoAcross(bricklayer, entry, Leaving);
                    else if (PartToBuild(door) is { } part)
                    {
                        bricklayer.Target = part.Id;
                        GoAcross(bricklayer, (part.X, part.Y), Climbing);
                    }
                    else Walking.Animate(bricklayer, ExpectingImage, ExpectingFrames);
                    break;
                case Climbing:
                    if (walking.Approach(bricklayer)) Walking.Animate(bricklayer, BricklayerImage);
                    else bricklayer.Action = Expecting;
                    break;
                case Expecting: Walking.Animate(bricklayer, ExpectingImage, ExpectingFrames); break;
                case Laying:
                    Walking.Animate(bricklayer, LayingImage, LayingFrames);
                    if (--bricklayer.Wait > 0) break;
                    bricklayer.Action = Choosing;
                    Lay(_city.Building(bricklayer.Target), door);
                    break;
                case Leaving:
                    if (walking.Approach(bricklayer)) Walking.Animate(bricklayer, BricklayerImage);
                    else GoHome(bricklayer);
                    break;
                default: _city.DeleteFigure(bricklayer); break;
            }
        }

        /// <summary>The next one of the lowest layer that has nobody on it.</summary>
        private Building? PartToBuild(Building door)
        {
            var unfinished = PartsOf(door).Where(part => part.Layers < Mastaba.LayersOf(part.Level)).ToArray();
            if (unfinished.Length == 0) return null;
            int lowest = unfinished.Min(part => part.Layers);
            var taken  = BricklayersOf(door).Where(HasPart).Select(f => f.Target).ToHashSet();
            foreach (var part in unfinished)
                if (part.Layers == lowest && !taken.Contains(part.Id)) return part;
            return null;
        }

        private void Lay(Building part, Building door)
        {
            part.Layers++;
            part.Stage = part.Layers == Mastaba.LayersOf(part.Level) ? (byte)1 : (byte)0;
            scene.Show(part, PlanOf(part).Bricks(part.Level, part.Layers, scene.Map.RandomAt(part.X, part.Y)));
            door.BlocksLeft--;
            Rate();
            if (door.BlocksLeft > 0) return;
            door.IsAnnounced = true;
            Finished?.Invoke();
            if (EntryOf(door) is not { } entry) return;

            // Nobody needs the way in anymore.
            scene.Remove(_city.Building(_city.BuildingAt(entry.X, entry.Y)));
            var terrain = scene.Map.TerrainAt(entry.X, entry.Y) & ~(Terrain.Building | Terrain.Road);
            scene.SetCell(entry, new CityCell(scene.Map.NumberOf(Ground.For(scene.Map, entry)), CityMap.SingleCell, terrain));
        }

        /// <summary>The rating of the finished ones, and half of what the others add once they are halfway up.</summary>
        private void Rate()
        {
            int done = 0, half = 0;
            foreach (var door in Doors())
            {
                var plan = PlanOf(door);
                if (door.BlocksLeft == 0) done += plan.Points;
                else if (door.BlocksLeft < plan.Blocks / 2) half += plan.Points;
            }
            int least = RatingOf(done), most = RatingOf(done + half);
            _city.Monument = Math.Max(_city.Monument, least + (most - least + 1) / 2);

            static int RatingOf(int points) => Math.Min(100, (int)(6.32 * Math.Sqrt(points) + 0.5));
        }

        /// <summary>Layers of bricks under someone's feet.</summary>
        public int LayersUnder(Figure figure) =>
            figure.Type is Bricklayer or Farming.Peasant or Puller or Sled && _city.BuildingAt(figure.At.X, figure.At.Y) is not 0 and var id
            && _city.Building(id) is { Type: BuildingCatalog.Monument } part ? part.Layers : 0;
    }
}
