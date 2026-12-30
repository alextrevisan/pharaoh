using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The works on mastabas and pyramids. Peasants from the work camps prepare the site and pull sleds of bricks or stone
    /// from the storage yards; bricklayers or stonemasons from the guilds wait on the parts and lay the blocks, one
    /// layer of the whole monument at a time, and carpenters build the ramps to the higher ones. What is stored, and
    /// how much material it takes, were measured in the original.
    /// </summary>
    internal sealed class PyramidWorks(CityScene scene, Walking walking, Sleds sleds) : IMonumentWorks
    {
        // Of the carpenters.
        private const FigureAction ToRamp = (FigureAction)9, MakingRamp = (FigureAction)10, CrossingToRamp = (FigureAction)12, LeavingRamp = (FigureAction)13;

        private const int UnitsPerBlock = 200, BlocksPerSled = Sleds.Units / UnitsPerBlock;
        private const int CellsInARow = 4; // that a peasant levels
        private const int StepsToLevel = 50, StepsToLay = 110, StepsToSmooth = 40, StepsToBuildRamp = 30, StepsToBuildCauseway = 200;

        // With those of the menu, where each size has its own.
        private static readonly HashSet<int> Types = [.. MonumentPlan.All.Select(plan => plan.Type)];

        private readonly SavedCity _city = scene.City;

        /// <summary>The last block of a monument is in place.</summary>
        public event Action<string>? Finished;
        /// <summary>There is one more block, or piece of the causeway.</summary>
        public event Action? Grew;

        // ---- The buildings.

        /// <summary>The first part of each one, which stands for the whole.</summary>
        public IEnumerable<Building> All => _city.Buildings().Where(b => b is { Type: BuildingCatalog.Monument, Level: 0 } && KnownPlanOf(b) != null);
        public int NumberOf(Building door) => PlanOf(door).Number;
        public int PointsOf(Building door) => PlanOf(door).Points;
        public bool Has(int type) => Types.Contains(type);

        /// <summary>The scenario asks for one more like it than there are.</summary>
        public bool CanBuild(int type) => MonumentPlan.OfType(type) is { } plan
            && All.Count(door => PlanOf(door) == plan) < _city.Scenario.Monuments.Count(monument => monument == plan.Number);

        /// <summary>Makes the parts of one that was just marked on the map.</summary>
        public bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells)
        {
            var plan = MonumentPlan.OfType(type)!;
            var site = cells.Where(at => TerrainAt(at) == Terrain.Building).ToArray();
            if (site.Length != plan.Columns * plan.Rows) return true;
            var (west, north) = (site.Min(at => at.X), site.Min(at => at.Y));

            if (_city.BuildingStore.New(plan.Parts.Count) is not { } parts) return true;

            Building? last = null;
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                var part = parts[i];
                var (x0, y0) = plan.Parts[i];
                part.Create(BuildingCatalog.Monument, west + x0, north + y0, MonumentPlan.PartSize, scene.Map);
                part.StartPart(plan, i, part.Cells().Any(at => plan.IsCorner(at.X - west, at.Y - north)) ? GroundStage.Staked : GroundStage.Marked);
                if (last is { } previous)
                {
                    part.Previous = previous.Id;
                    previous.Next = part.Id;
                }
                else
                {
                    part.BlocksLeft = plan.Blocks;
                }
                last = part;
                foreach (var (x, y) in part.Cells()) _city.BuildingStore.SetAt(x, y, part.Id);
            }

            foreach (var (x, y) in cells.Where(at => TerrainAt(at) == (Terrain.Building | Terrain.Road)))
            {
                if (_city.BuildingStore.New() is not { } entry) return true;
                entry.Create(BuildingCatalog.MonumentEntry, x, y, 1, scene.Map);
                entry.Site = parts[0].Id;
                _city.BuildingStore.SetAt(x, y, entry.Id);
            }

            return true;

            // The roads around the planks may have been redrawn too.
            Terrain TerrainAt((int X, int Y) at) => scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road);
        }

        /// <summary>Only this part, as all the cells are cleared one by one, with the way in and the causeway.</summary>
        public void Remove(Building part) => scene.Remove(part);

        /// <summary>What the building is a part of. All the monuments of a city are of the same kind.</summary>
        public MonumentPlan PlanOf(Building part) => KnownPlanOf(part) ?? Mastaba.Small;
        private MonumentPlan? KnownPlanOf(Building part) => MonumentPlan.Of(scene.Map.Monument, part.MonumentSize);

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

        /// <summary>The first part, given any other or the way in.</summary>
        public Building DoorOf(Building part)
        {
            if (part.Type == BuildingCatalog.MonumentEntry)
            {
                foreach (var door in All)
                    if (door.Id == part.Site) return door;
                foreach (var door in All)
                    if (EntryOf(door) == (part.X, part.Y)) return door;
            }
            if (Causeway.Has(part.Type))
                return All.Where(door => CausewayFrom(door) is var (x, y) && y == part.Y && x <= part.X).OrderByDescending(door => door.X).FirstOrDefault(part);
            for (int i = PlanOf(part).Parts.Count; i > 0 && part.Level != 0 && part.Previous != 0; i--) part = _city.Building(part.Previous);
            return part;
        }

        /// <summary>Everything that goes when it is demolished: the parts, the way in and the causeway, even what is only marked.</summary>
        public IReadOnlyCollection<(int X, int Y)> CellsOf(Building part)
        {
            var door  = DoorOf(part);
            var cells = PartsOf(door).SelectMany(part => part.Cells()).ToHashSet();
            if (EntryOf(door) is { } entry && _city.BuildingAt(entry.X, entry.Y) is not 0 and var id && _city.Building(id).Type == BuildingCatalog.MonumentEntry) cells.Add(entry);
            if (CausewayFrom(door) is var (x, y))
                for (; IsOfCauseway((x, y)); x += Causeway.PieceSize) cells.UnionWith(Causeway.CellsOf((x, y)));
            return cells;

            bool IsOfCauseway((int X, int Y) at) => scene.Map.Contains(at.X, at.Y)
                && (_city.BuildingAt(at.X, at.Y) is not 0 and var piece ? Causeway.Has(_city.Building(piece).Type) : (scene.Map.TerrainAt(at.X, at.Y) & Terrain.OpenSite) != 0);
        }

        /// <summary>The monument someone works for, or null if it is gone.</summary>
        private Building? DoorFor(int id) => IsPart(id) ? DoorOf(_city.Building(id)) : null;
        private bool IsPart(int id) => id != 0 && _city.Building(id) is { InUse: true, Type: BuildingCatalog.Monument };

        public bool IsBeingLeveled(Building door) => Groundwork.IsUnderWay(PartsOf(door));

        /// <summary>The work that the ground needs now.</summary>
        public GroundStage GroundOf(Building door) => (GroundStage)PartsOf(door).Min(part => part.Stage);

        // The last way in that was found for each door, as everybody at work asks for it all the time.
        private readonly Dictionary<(int Door, int X, int Y), (int Id, int X, int Y)> _entries = [];

        /// <summary>Its way in. That of another monument may be beside it too.</summary>
        private (int X, int Y)? EntryOf(Building door)
        {
            var key = (door.Id, door.X, door.Y);
            if (_entries.TryGetValue(key, out var known) && _city.Building(known.Id) is { InUse: true, Type: BuildingCatalog.MonumentEntry } same
                && (same.X, same.Y) == (known.X, known.Y)) return (known.X, known.Y);
            _entries.Remove(key);
            if (FindEntryOf(door) is not { } entry) return null;
            _entries[key] = (entry.Id, entry.X, entry.Y);
            return (entry.X, entry.Y);
        }

        private Building? FindEntryOf(Building door)
        {
            var plan = PlanOf(door);
            var (west, north) = (door.X - plan.Handle.X, door.Y - plan.Handle.Y);
            var near = _city.Buildings().Where(b => b.Type == BuildingCatalog.MonumentEntry
                && b.X >= west - 1 && b.X <= west + plan.Columns && b.Y >= north - 1 && b.Y <= north + plan.Rows).ToArray();
            return near.Length == 0 ? null : near.OrderByDescending(b => b.Site == door.Id).First();
        }

        /// <summary>The closest way to each monument from where the distances are measured. The finished ones have no entry, but whoever wants can get close.</summary>
        public IEnumerable<(Building Door, (int X, int Y) Way)> WaysTo(int[,] distances)
        {
            foreach (var door in All)
            {
                var plan = PlanOf(door);
                var (west, north) = (door.X - plan.Handle.X, door.Y - plan.Handle.Y);
                var ways = EntryOf(door) is { } entry ? [entry]
                    : from y in Enumerable.Range(north - 1, plan.Rows + 2) from x in Enumerable.Range(west - 1, plan.Columns + 2)
                      where x < west || x == west + plan.Columns || y < north || y == north + plan.Rows select (X: x, Y: y);
                var closest = ways.Where(at => scene.Map.Contains(at.X, at.Y) && distances[at.X, at.Y] > 0).OrderBy(at => distances[at.X, at.Y]).Take(1);
                foreach (var way in closest) yield return (door, way);
            }
        }

        // ---- Peasants.

        private IEnumerable<Figure> PeasantsOf(Building door) =>
            _city.Figures().Where(f => f.Type == Farming.Peasant && f.Home == door.Id && f.Action is Monuments.ToYard or Monuments.ToSite or Monuments.Hauling or Monuments.Unloading or Monuments.Crossing or Monuments.Leveling);

        /// <summary>A camp has a peasant to spare, who works on the ground or goes for material.</summary>
        public bool SendPeasant(Building camp)
        {
            foreach (var door in All.Where(door => door.BlocksLeft > 0 && !IsHelped).ToArray())
            {
                if (EntryOf(door) is not { } entry) continue;
                var others = PeasantsOf(door).ToArray();
                if (IsBeingLeveled(door))
                {
                    if (GroundworkOf(door).PartsToWorkOn <= others.Length) continue;
                    if (Start(Monuments.ToSite, entry) is { } peasant) peasant.Target = door.Id;
                    return true;
                }

                foreach (int material in PlanOf(door).Materials)
                {
                    int waiting = LayersOf(door).Count(f => f.Action == Crew.Of(f.Type).Expecting && NextMaterial(_city.Building(f.Target)) == material);
                    int coming  = others.Count(f => MaterialOf(f, door) == material);
                    if (coming * BlocksPerSled >= waiting || sleds.YardFor(entry, material) is not { } yard) continue;
                    if (Start(Monuments.ToYard, yard.Road) is { } leader) (leader.Target, leader.Resource) = (yard.Id, (byte)material);
                    return true;
                }

                Figure? Start(FigureAction action, (int X, int Y) to)
                {
                    if (sleds.Send(Farming.Peasant, camp, to, door.Id, action, Farming.PeasantImage) is not { } figure) return null;
                    figure.Home = door.Id;
                    return figure;
                }
            }
            return false;
        }

        /// <summary>What a peasant goes for or brings. Older saved games do not tell.</summary>
        private int MaterialOf(Figure leader, Building door) => leader.Resource != 0 ? leader.Resource : PlanOf(door).Materials[0];

        private Groundwork GroundworkOf(Building door) => new(scene, PlanOf(door), PartsOf(door));

        public bool HasPeasant(Figure peasant) => IsPart(peasant.Home);

        public void MovePeasant(Figure peasant, Func<bool> isNeededInFarms)
        {
            if (DoorFor(peasant.Home) is not { } door || EntryOf(door) is not { } entry)
            {
                _city.FigureStore.Delete(peasant);
                return;
            }
            switch (peasant.Action)
            {
                case Monuments.ToSite:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (CellToLevel(door) is { } cell) Sleds.GoAcross(peasant, cell, Monuments.Crossing);
                    else sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Crossing:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else
                    {
                        peasant.Action = Monuments.Leveling;
                        peasant.Wait   = StepsToLevel;
                        peasant.Frame  = 0;
                    }
                    break;
                case Monuments.Leveling:
                    Walking.Animate(peasant, Monuments.LevelingImage, Monuments.LevelingFrames);
                    if (--peasant.Wait > 0) break;
                    GroundworkOf(door).Work(peasant.Destination);
                    if (++peasant.CellsLeveled < CellsInARow && !isNeededInFarms() && CellToLevel(door) is { } next) Sleds.GoAcross(peasant, next, Monuments.Crossing);
                    else Sleds.GoAcross(peasant, entry, Monuments.Leaving);
                    break;
                case Monuments.Leaving:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.ToYard:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Farming.PeasantImage);
                    else if (!sleds.Load(peasant, entry, MaterialOf(peasant, door))) sleds.GoHome(peasant, Monuments.PeasantGoingHome);
                    break;
                case Monuments.Hauling:
                    if (walking.Walk(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else if (!Needs(door, MaterialOf(peasant, door))) _city.FigureStore.Delete(peasant);
                    else if (Waiting(door, MaterialOf(peasant, door)) is { } first) Sleds.GoAcross(peasant, first.At, Monuments.Unloading);
                    break;
                case Monuments.Unloading:
                    if (walking.Approach(peasant)) Walking.Animate(peasant, Sleds.PullingImage);
                    else Unload(peasant, door);
                    break;
                default: _city.FigureStore.Delete(peasant); break;
            }
        }

        /// <summary>The next cell that nobody has worked on nor is about to.</summary>
        private (int X, int Y)? CellToLevel(Building door)
        {
            var taken = PeasantsOf(door).Where(f => f.Action is Monuments.Crossing or Monuments.Leveling).Select(f => f.Destination).ToHashSet();
            return IsBeingLeveled(door) ? GroundworkOf(door).NextCell(taken) : null;
        }

        /// <summary>There are blocks of this material to lay yet.</summary>
        public bool Needs(Building door, int material) => PartsOf(door).Any(part => !IsLaid(part) && PlanOf(part).Needs(part.Level, part.Height, material));

        /// <summary>The one that expects a block of this material on the first of the parts.</summary>
        private Figure? Waiting(Building door, int material)
        {
            var waiting = LayersOf(door).Where(f => f.Action == Crew.Of(f.Type).Expecting && NextMaterial(_city.Building(f.Target)) == material).ToArray();
            return waiting.Length == 0 ? null : waiting.MinBy(f => _city.Building(f.Target).Level);
        }

        /// <summary>Gives a block to each one that waits, and stays until there are no more.</summary>
        private void Unload(Figure leader, Building door)
        {
            int material = MaterialOf(leader, door);
            while (leader.Amount >= UnitsPerBlock && Waiting(door, material) is { } layer)
            {
                leader.Amount -= UnitsPerBlock;
                layer.Action   = Crew.Of(layer.Type).Laying;
                layer.Wait     = StepsToLay;
                layer.Frame    = 0;
            }
            if (leader.Amount < UnitsPerBlock || !Needs(door, material)) _city.FigureStore.Delete(leader);
        }

        // ---- Bricklayers and stonemasons.

        /// <summary>What the next block of a part is made of, or null if only smoothing is left.</summary>
        private int? NextMaterial(Building part) => IsLaid(part) ? null : PlanOf(part).MaterialOf(part.Level, PlanOf(part).NextHeight(part.Height));
        private static bool IsLaid(Building part) => part.Stage == (byte)GroundStage.Finished;

        // The part that someone from a guild works on is its target.
        private IEnumerable<Figure> LayersOf(Building door)
        {
            return _city.Figures().Where(f => f.Type is Monuments.Bricklayer or Monuments.Stonemason && DoorFor(f.Target)?.Id == door.Id);
        }

        public bool Send(Building guild, int type, int image) => type == Monuments.Carpenter ? SendCarpenter(guild, image) != null : SendLayer(guild, Crew.Of(type), image);

        // In the saves of the original, whoever is on a monument does not tell on which part.
        public bool Employs(Figure figure) => IsPart(figure.Target) || figure is { Target: 0, Type: Monuments.Bricklayer or Monuments.Stonemason };

        public bool Move(Figure figure, int walkingImage) => figure.Type == Monuments.Carpenter ? MoveCarpenter(figure, walkingImage) : MoveLayer(figure, walkingImage);

        private bool SendLayer(Building guild, Crew crew, int image)
        {
            foreach (var door in All.Where(door => PlanOf(door).Guilds.Contains(crew.Guild)).ToArray())
            {
                if (IsHelped || IsBeingLeveled(door) || WorkFor(crew, door) <= LayersOf(door).Count(f => f.Type == crew.Figure) || EntryOf(door) is not { } entry) continue;
                return SendTo(guild, door, entry, crew.Figure, crew.ToWork, image);
            }
            return false;
        }

        // Someone who finds no way is gone at once, and still counts as sent: nobody looks for another monument instead.
        private bool SendTo(Building guild, Building part, (int X, int Y) entry, int type, FigureAction action, int image)
        {
            if (walking.Appear(type, guild.Road, action) is not { } figure) return false;
            (figure.Building, figure.Target, figure.Image) = (guild.Id, part.Id, image);
            if (!walking.Head(figure, entry)) _city.FigureStore.Delete(figure);
            return true;
        }

        private bool MoveLayer(Figure layer, int walkingImage)
        {
            var crew = Crew.Of(layer.Type);
            // In the saves of the original, whoever is on a monument does not tell on which part, and has something else for the exact place.
            if (layer.Target == 0 && layer.Action != crew.ToWork && _city.BuildingAt(layer.At.X, layer.At.Y) is not 0 and var under)
            {
                layer.Target = under;
                if (layer.Type == Monuments.Bricklayer && !crew.HasPart(layer) && layer.Action != crew.Leaving) layer.Action = crew.Choosing; // was going to another part
                layer.Fine   = (layer.At.X * Figure.CellLength, layer.At.Y * Figure.CellLength);
            }
            bool isResting = layer.Action == crew.Expecting || layer.Action == crew.Choosing && layer.Wait % StepsBetweenLooks != 0;
            if (isResting && _city.Building(layer.Target) is { InUse: true, Type: BuildingCatalog.Monument })
            {
                Rest(layer, crew);
                return true;
            }
            if (DoorFor(layer.Target) is not { } door || EntryOf(door) is not { } entry)
            {
                _city.FigureStore.Delete(layer);
                return true;
            }
            if (layer.Action == crew.ToWork)
            {
                if (walking.Walk(layer)) Walking.Animate(layer, walkingImage);
                else layer.Action = crew.Choosing;
            }
            else if (layer.Action == crew.Choosing)
            {
                if (WorkFor(crew, door) <= LayersOf(door).Count(f => f.Type == crew.Figure && crew.HasPart(f))) Sleds.GoAcross(layer, entry, crew.Leaving);
                else if (PartToBuild(door, crew) is { } part)
                {
                    layer.Target = part.Id;
                    Sleds.GoAcross(layer, (part.X, part.Y), crew.Climbing);
                }
                else if (!GoToCauseway(layer, door)) Rest(layer, crew);
            }
            else if (layer.Action == crew.Climbing)
            {
                if (walking.Approach(layer)) Walking.Animate(layer, walkingImage);
                else if (IsOnCauseway(layer)) (layer.Action, layer.Wait, layer.Frame) = (crew.Laying, StepsToBuildCauseway, 0);
                else if (!IsLaid(_city.Building(layer.Target))) (layer.Action, layer.Wait) = (crew.Expecting, 0);
                else (layer.Action, layer.Wait, layer.Frame) = (crew.Laying, StepsToSmooth, 0);
            }
            else if (layer.Action == crew.Laying)
            {
                bool isOnCauseway = IsOnCauseway(layer);
                if (!isOnCauseway && !IsLaid(_city.Building(layer.Target)) && StepsToLay - layer.Wait < crew.Lifting.Steps) Walking.Animate(layer, crew.Lifting.Image, crew.Lifting.Frames);
                else Walking.Animate(layer, crew.LayingImage, crew.LayingFrames);
                if (--layer.Wait > 0) return true;
                layer.Action = crew.Choosing;
                if (isOnCauseway) BuildPiece(door);
                else Lay(_city.Building(layer.Target), door);
            }
            else if (layer.Action == crew.Leaving)
            {
                if (walking.Approach(layer)) Walking.Animate(layer, walkingImage);
                else return false;
            }
            else _city.FigureStore.Delete(layer);
            return true;
        }

        private const int StepsBetweenLooks = 8; // whoever is idle does not look for something to do all the time

        /// <summary>Whoever has nothing to do stands still for a while, moves, looks around and stands still again. Each one at a different time.</summary>
        private void Rest(Figure layer, Crew crew)
        {
            const int apart = 13, lookingAround = 2;
            layer.Wait = layer.Wait is < 0 or short.MaxValue ? 0 : layer.Wait + 1;
            int time = layer.Wait / 2 + layer.Id * apart, part = time / crew.ExpectingFrames % 4;
            if (part == lookingAround && time % 8 == 4)
                layer.Direction = (byte)((layer.Facing + scene.Random.Next(4) switch { 0 => 1, 1 => Paths.Directions.Length - 1, _ => 0 }) % Paths.Directions.Length);
            layer.Frame = (byte)(part switch { 0 => time / 4 % 2, 1 => time % crew.ExpectingFrames, _ => 0 });
            layer.Image = crew.ExpectingImage + layer.Facing + Paths.Directions.Length * layer.Frame;
        }

        /// <summary>
        /// The next one of the lowest layer that has nobody on it, or null if they are all taken, wait for a ramp or are for the
        /// other guild, if one is given. In a pyramid, the farthest from the ramp to that layer goes first. The sides are smoothed from the top.
        /// </summary>
        private Building? PartToBuild(Building door, Crew? crew)
        {
            var plan       = PlanOf(door);
            var parts      = PartsOf(door);
            var taken      = LayersOf(door).Where(f => Crew.Of(f.Type).HasPart(f) && !IsOnCauseway(f)).Select(f => f.Target).ToHashSet();
            var unfinished = parts.Where(part => !IsLaid(part)).ToArray();
            bool isSmoothing = unfinished.Length == 0;
            if (isSmoothing) unfinished = plan.IsSmoothed && crew is not { Figure: not Monuments.Stonemason } ? parts.Where(part => part.Layer > 0).ToArray() : [];
            if (unfinished.Length == 0) return null;
            int height = isSmoothing ? unfinished.Max(part => part.Height) : unfinished.Min(part => part.Height);
            var free   = unfinished.Where(part => part.Height == height && !taken.Contains(part.Id)
                && (isSmoothing || crew == null || MonumentPlan.GuildFor(NextMaterial(part)!.Value) == crew.Guild)).ToArray();
            if (free.Length == 0) return null;
            if (plan is not Pyramid pyramid) return free[0];

            // The stone cannot go up without all the ramps on its way.
            if (!isSmoothing && pyramid.Ramps.Any(ramp => ramp.Height <= height && parts[ramp.Part].Ramp == 0)) return null;
            var from = parts[pyramid.Ramps.Where(ramp => ramp.Height >= height).Append(pyramid.Ramps[^1]).First().Part];
            return free.MaxBy(part => (part.X - from.X) * (part.X - from.X) + (part.Y - from.Y) * (part.Y - from.Y));
        }

        /// <summary>What there is to do for the people of one of the guilds.</summary>
        private int BlocksFor(Crew crew, Building door)
        {
            var plan = PlanOf(door);
            if (plan.Guilds.Count() == 1) return door.BlocksLeft;
            int bricks = PartsOf(door).Where(part => !IsLaid(part)).Sum(part => Enumerable.Range(1, plan.HeightOf(part.Level))
                .Count(height => height > part.Height && plan.MaterialOf(part.Level, height) == BuildingCatalog.Bricks));
            return crew.Guild == BuildingCatalog.BricklayersGuild ? bricks : door.BlocksLeft - bricks;
        }

        private void Lay(Building part, Building door)
        {
            var plan = PlanOf(part);
            if (IsLaid(part))
            {
                part.Layer--;
                if (part.Ramp > part.Height) part.SetRamp((Pyramid)plan, 0);
                scene.Show(part, ((Pyramid)plan).SmoothedOf(part.Level, part.Layer));
            }
            else
            {
                part.Height = plan.NextHeight(part.Height);
                part.Stage = (byte)(part.Height == plan.HeightOf(part.Level) ? GroundStage.Finished : GroundStage.Laying);
                scene.Show(part, plan.BlocksOf(part.Level, part.Height, scene.Map.RandomAt(part.X, part.Y)));
            }
            door.BlocksLeft--;
            Grew?.Invoke();
            if (IsDone(door)) Finish(door, plan);
        }

        /// <summary>All the blocks are there, and the causeway.</summary>
        public bool IsDone(Building door) => door.BlocksLeft == 0 && MissingPiece(door) == null;

        private void Finish(Building door, MonumentPlan plan)
        {
            if (plan is Pyramid pyramid)
                foreach (var each in PartsOf(door)) each.SetRamp(pyramid, 0);
            door.IsAnnounced = true;
            Finished?.Invoke(plan.Archive.ToLowerInvariant());
            if (EntryOf(door) is not { } entry) return;

            // Nobody needs the way in anymore.
            scene.Remove(_city.Building(_city.BuildingAt(entry.X, entry.Y)));
            var terrain = scene.Map.TerrainAt(entry.X, entry.Y) & ~(Terrain.Building | Terrain.Road);
            scene.SetCell(entry, new CityCell(scene.Map.NumberOf(Ground.For(scene.Map, entry)), CityMap.SingleCell, terrain));
        }

        // ---- The causeway. It takes no material, and the stonemasons who have nothing else to do make it, one at a time.

        private (int X, int Y)? CausewayFrom(Building door) =>
            (PlanOf(door) as Pyramid)?.Causeway is { } start ? (door.X - PlanOf(door).Handle.X + start.X, door.Y - PlanOf(door).Handle.Y + start.Y) : null;

        private ((int X, int Y) At, int Type)? MissingPiece(Building door) => CausewayFrom(door) is { } start ? Causeway.FirstMissing(scene.Map, start, TypeAt) : null;
        private int? TypeAt((int X, int Y) at) => _city.BuildingAt(at.X, at.Y) is not 0 and var id ? _city.Building(id).Type : null;

        /// <summary>Someone goes to a place of the causeway where there is nothing yet, or works there.</summary>
        private bool IsOnCauseway(Figure mason) => mason is { Type: Monuments.Stonemason, Destination: var (x, y) } && Crew.Of(mason.Type).HasPart(mason)
            && _city.BuildingAt(x, y) == 0 && (scene.Map.TerrainAt(x, y) & Terrain.OpenSite) != 0;

        /// <summary>What there is to do for one of the guilds, counting the causeway as one more block.</summary>
        private int WorkFor(Crew crew, Building door) => BlocksFor(crew, door) + (crew.Figure == Monuments.Stonemason && MissingPiece(door) != null ? 1 : 0);

        private bool GoToCauseway(Figure mason, Building door)
        {
            if (mason.Type != Monuments.Stonemason || MissingPiece(door) is not { } piece || LayersOf(door).Any(IsOnCauseway)) return false;
            mason.Target = door.Id;
            Sleds.GoAcross(mason, piece.At, Crew.Of(mason.Type).Climbing);
            return true;
        }

        private void BuildPiece(Building door)
        {
            if (PlanOf(door) is not Pyramid plan || MissingPiece(door) is not var (at, type) || _city.BuildingStore.New() is not { } piece) return;
            piece.Create(type, at.X, at.Y, Causeway.PieceSize, scene.Map);
            piece.Sector      = Sector.None;
            piece.IsFireproof = true;
            foreach (var (x, y) in piece.Cells())
            {
                var cell = scene.Map.CellAt(x, y);
                scene.SetCell((x, y), cell with { Terrain = cell.Terrain & ~Terrain.OpenSite | Terrain.Building });
                _city.BuildingStore.SetAt(x, y, piece.Id);
            }
            scene.Show(piece, plan.ImageOfCauseway(type));
            Grew?.Invoke();
            if (IsDone(door)) Finish(door, plan);
        }

        // ---- Carpenters and ramps.

        /// <summary>The next ramp of a pyramid that can be built and that nobody is building.</summary>
        private (Building Part, Ramp Ramp)? RampToBuild(Building door)
        {
            if (PlanOf(door) is not Pyramid plan || IsBeingLeveled(door)) return null;
            var parts = PartsOf(door);
            if (parts.Count < plan.Parts.Count || parts.All(IsLaid)) return null;
            var taken = _city.Figures().Where(f => f.Type == Monuments.Carpenter && f.Action is ToRamp or CrossingToRamp or MakingRamp).Select(f => f.Target).ToHashSet();
            foreach (var ramp in plan.Ramps)
                if (parts[ramp.Part] is { Ramp: 0 } part && part.Height >= ramp.Height && !taken.Contains(part.Id)) return (part, ramp);
            return null;
        }

        /// <summary>All the work done in the guild goes into one ramp. The part it leans on, even if the carpenter found no way, or null if nobody came out.</summary>
        public Building? SendCarpenter(Building guild, int image)
        {
            foreach (var door in All.Where(door => door.BlocksLeft > 0 && !IsHelped).ToArray())
                if (EntryOf(door) is { } entry && RampToBuild(door) is { } next) return SendTo(guild, next.Part, entry, Monuments.Carpenter, ToRamp, image) ? next.Part : null;
            return null;
        }

        private bool MoveCarpenter(Figure carpenter, int walkingImage)
        {
            if (DoorFor(carpenter.Target) is not { } door || EntryOf(door) is not { } entry)
            {
                _city.FigureStore.Delete(carpenter);
                return true;
            }
            var part = _city.Building(carpenter.Target);
            switch (carpenter.Action)
            {
                case ToRamp:
                    if (walking.Walk(carpenter)) Walking.Animate(carpenter, walkingImage);
                    else Sleds.GoAcross(carpenter, (part.X, part.Y), CrossingToRamp);
                    break;
                case CrossingToRamp:
                    if (walking.Approach(carpenter)) Walking.Animate(carpenter, walkingImage);
                    else
                    {
                        carpenter.Action = MakingRamp;
                        carpenter.Wait   = StepsToBuildRamp;
                        carpenter.Frame  = 0;
                    }
                    break;
                case MakingRamp:
                    Walking.Animate(carpenter, Monuments.BuildingImage, Monuments.BuildingFrames);
                    if (--carpenter.Wait > 0) break;
                    AddRamp(door, part);
                    Sleds.GoAcross(carpenter, entry, LeavingRamp);
                    break;
                case LeavingRamp:
                    if (walking.Approach(carpenter)) Walking.Animate(carpenter, walkingImage);
                    else return false;
                    break;
                default: _city.FigureStore.Delete(carpenter); break;
            }
            return true;
        }

        private void AddRamp(Building door, Building part)
        {
            if (PlanOf(door) is not Pyramid plan) return;
            var ramp = plan.Ramps.First(each => each.Part == part.Level);
            part.SetRamp(plan, ramp.Height);
            if (ramp.Partner is { } partner) PartsOf(door)[partner].SetRamp(plan, ramp.Height);
        }

        /// <summary>A pyramid has gone as far as it can without another ramp.</summary>
        public bool NeedsRamp(Building door) => RampToBuild(door) != null;

        /// <summary>The ramps there are now, each with the part it leans on.</summary>
        public IEnumerable<(Building Part, RampImage Ramp)> Ramps(int turn = 0)
        {
            if (All.Where(door => door.BlocksLeft > 0).ToArray() is not { Length: > 0 } doors) yield break;
            foreach (var door in doors)
                if (PlanOf(door) is Pyramid plan)
                    foreach (var part in PartsOf(door))
                        if (part.Ramp > 0 && plan.RampOf(part.Level, part.Ramp, turn) is { } ramp) yield return (part, ramp);
        }

        // ---- The help of the gods.

        private const int HalfDone = 50, AlmostDone = 75;

        /// <summary>How much a god may help the largest monument: 2 until it is half done, then 1, and 0 when it is too late or there is none.</summary>
        internal int HelpWanted
        {
            get
            {
                var doors = All.ToArray();
                if (doors.Length == 0) return 0;
                int progress = ProgressOf(doors.MaxBy(door => door.MonumentSize));
                return progress < HalfDone ? 2 : progress < AlmostDone ? 1 : 0;
            }
        }

        /// <summary>From now on the monuments grow by themselves for a while, and the people who worked on them stand aside.</summary>
        internal void Help(int strength)
        {
            int steps = int.MaxValue;
            foreach (var door in All.Where(door => !IsDone(door)).ToArray())
            {
                foreach (var figure in PeasantsOf(door).Concat(LayersOf(door)).Concat(CarpentersOf(door)).ToArray()) _city.FigureStore.Delete(figure);
                int share = PlanOf(door).Parts.Count * strength;
                steps = Math.Min(steps, IsBeingLeveled(door) ? Math.Min(GroundworkOf(door).PlacesLeft + 1, share * 2) : share);
            }
            if (steps != int.MaxValue) _city.Gods.StepsOfHelp = steps;
        }

        private IEnumerable<Figure> CarpentersOf(Building door) => _city.Figures().Where(f => f.Type == Monuments.Carpenter && DoorFor(f.Target)?.Id == door.Id);

        private bool IsHelped => _city.Gods.StepsOfHelp > 0;

        /// <summary>One step of the help of a god, which does in each monument the work of one person.</summary>
        internal void ContinueHelp()
        {
            if (!IsHelped || --_city.Gods.StepsOfHelp == 0) return;
            foreach (var door in All.Where(door => !IsDone(door)).ToArray())
            {
                if (IsBeingLeveled(door))
                {
                    if (CellToLevel(door) is { } cell) GroundworkOf(door).Work(cell);
                    continue;
                }
                while (RampToBuild(door) is { } next) AddRamp(door, next.Part);
                if (PartToBuild(door, null) is { } part) Lay(part, door);
                else BuildPiece(door);
            }
        }

        /// <summary>The layers of blocks under the step that the image of a part shows, or zero for any other building.</summary>
        public static int LayersUnder(SavedCity city, Building building) => building.Type != BuildingCatalog.Monument ? 0
            : MonumentPlan.Of(city.Map.Monument, building.MonumentSize)?.LayersBelow(building.Step) ?? building.Step * MonumentPlan.Layers;

        /// <summary>What the foreman counts. A sled brings the blocks of two parts.</summary>
        public MonumentAccount AccountOf(Building door)
        {
            const int partsOfSled = 2;
            var plan  = PlanOf(door);
            var parts = PartsOf(door);
            int Layers(int height) => height == 0 ? 0 : plan.LayersBelow((height - 1) / MonumentPlan.Layers) + (height - 1) % MonumentPlan.Layers + 1;
            IReadOnlyList<(int, int)> Count(IEnumerable<int> materials) => [.. plan.Materials.Select(material => (material, materials.Count(each => each == material) / partsOfSled))];
            // Blocks that were laid are smoothed later, which takes no more of them.
            IEnumerable<int> From(Building part, int height)
            {
                for (int next = plan.NextHeight(height); next <= plan.HeightOf(part.Level); next = plan.NextHeight(next)) yield return plan.MaterialOf(part.Level, next);
            }

            bool isLeveled = !IsBeingLeveled(door);
            var open       = isLeveled ? parts.Where(part => !IsLaid(part)).ToArray() : [.. parts];
            int courses    = open.Length == 0 || !isLeveled ? 0 : open.Min(part => Layers(part.Height));
            return new MonumentAccount(plan.Number, ProgressOf(door), Count(open.SelectMany(part => From(part, isLeveled ? part.Height : 0)).ToArray()))
            {
                Total   = Count(parts.SelectMany(part => From(part, 0)).ToArray()),
                Courses = courses,
                Course  = isLeveled && open.Length > 0 ? Count(open.Where(part => Layers(part.Height) == courses).Select(part => plan.MaterialOf(part.Level, plan.NextHeight(part.Height))).ToArray()) : [],
            };
        }

        /// <summary>From 0 to 100. Leveling the ground is a twentieth of the work.</summary>
        public int ProgressOf(Building door)
        {
            const int leveling = 5, allCells = 4;
            var (plan, parts) = (PlanOf(door), PartsOf(door));
            if (IsDone(door)) return 100;
            if (IsBeingLeveled(door))
                return parts.Sum(part => part.Stage <= (byte)GroundStage.Finished ? allCells : System.Numerics.BitOperations.PopCount(part.ReadyCells)) * leveling / (parts.Count * allCells);
            return Math.Min(99, (plan.Blocks - door.BlocksLeft) * (100 - leveling) / plan.Blocks + leveling);
        }

        /// <summary>The blocks under someone's feet: how many layers, and the cell where the map has them.</summary>
        public (int Layers, Building Part)? Under(Figure figure) =>
            figure.Type is Monuments.Bricklayer or Monuments.Stonemason or Monuments.Carpenter or Farming.Peasant or Monuments.Puller or Monuments.Sled && _city.BuildingAt(figure.At.X, figure.At.Y) is not 0 and var id
            && _city.Building(id) is { Type: BuildingCatalog.Monument } part
                ? (LayersUnder(_city, part) + (IsLaid(part) ? PlanOf(part).LayersOf(part.Step) : part.Layer), part) : null;
    }
}
