using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A person or animal to draw, maybe standing on some layers of bricks. The position is in cells, and the image is an index in its archive.</summary>
    public readonly record struct VisibleFigure(int Id, int Image, float X, float Y, VisibleCart? Cart = null, int Layers = 0, VisibleStandard? Standard = null, string Archive = "SprMain", int Height = 0, (int X, int Y)? Perch = null, (int X, int Y)? Blocks = null, int Company = 0);

    /// <summary>What a figure pushes, or the horses that pull it. The position is in pixels from the figure.</summary>
    public readonly record struct VisibleCart(int Image, int X, int Y, string Archive = "SprMain", bool IsBehind = false, bool IsHarnessed = false);

    public enum FarmWork { Tilling, Sowing, Reaping }

    /// <summary>Someone at work in a cell of a farm, and the side he looks to, clockwise from the north.</summary>
    public readonly record struct Farmhand(int Farm, (int X, int Y) At, FarmWork Work, int Side);

    /// <summary>The standard of a company. The images are of the general archive: the badge goes over the pole, and the others on top.</summary>
    public readonly record struct VisibleStandard(int Pole, int Badge, int Flag, int Emblem);

    /// <summary>What the player sees and hears of the city. Nothing here changes it, not even the overlay or the turn of the view.</summary>
    public sealed class CityView
    {
        private const int FirstSprite = 683; // what separates the stored number from the index in SprMain
        private const int OverTheMast = 82; // how high the emblem of a company goes in its ship
        private const float MiddleOfPart = 0.5f;

        private readonly CityScene _scene;
        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly Overlays _overlays;
        private readonly WorksByKind _works;
        private readonly Army _army;
        private readonly Farming _farming;
        private readonly Flood _flood;
        private readonly Walking _walking;
        private Rounds? _rounds;
        private (Overlay, bool IsForced, IReadOnlyList<PatrolledCell>)? _onOverlay;

        internal CityView(CityScene scene, Overlays overlays, WorksByKind works, Army army, Farming farming, Flood flood, Walking walking)
        {
            (_scene, _city, _map) = (scene, scene.City, scene.Map);
            (_overlays, _works, _army, _farming, _flood, _walking) = (overlays, works, army, farming, flood, walking);
        }

        /// <summary>How many quarters to the right the player turned the view. It changes what the lists of what is seen have, and nothing else.</summary>
        public int Turn { get => _overlays.Turn; set => _overlays.Turn = Turning.Normal(value); }

        private (int X, int Y) LeftOf(Building part) => Turning.LeftOf(part.X, part.Y + part.Size - 1, part.Size, Turn);

        public IEnumerable<VisibleFigure> VisibleFigures() =>
            (from figure in _city.Figures()
            where !figure.IsHidden && figure.Image > FirstSprite && _overlays.Sees(figure) && !IsOnSunkenRoad(figure)
            let sprite = Fighters.Find(Sides.ImageOf(figure, Turn), _city.Scenario.Enemy)
            let blocks = _works.Pyramids.Under(figure)
            let middle = blocks != null && figure.Type is Monuments.Bricklayer or Monuments.Stonemason ? MiddleOfPart : 0 // he is in the first of the four cells
            select new VisibleFigure(figure.Id, sprite.Index,
                figure.Fine.X / (float)Figure.CellLength + middle, figure.Fine.Y / (float)Figure.CellLength + middle,
                figure.Type is Carts.Man or Industry.YardMan or Docks.Docker or Army.Charioteer or Fighters.EgyptianCharioteer or Fighters.ForeignCharioteer && figure.CartImage > FirstSprite ? CartOf(figure) : null,
                blocks?.Layers ?? 0, figure.Type == Army.Standard ? _army.Look(figure) : null, sprite.Archive, figure.Type == Army.Standard && _army.IsAboard(figure) ? OverTheMast : middle > 0 ? 0 : figure.Height, Blocks: blocks is var (_, part) ? LeftOf(part) : null,
                Company: Army.IsSoldier(figure.Type) || figure.Type == Army.Standard ? figure.Company : 0)).Concat(OnScaffold());

        // The men of the farms wait for room in the granaries beside them, and with their load, also while the river covers the road.
        private bool IsOnSunkenRoad(Figure figure) => figure.Type == Carts.Man && _map.Contains(figure.At.X, figure.At.Y)
            && (_map.TerrainAt(figure.At.X, figure.At.Y) & Terrain.SunkenRoad) != 0;

        // Whoever works on an obelisk, a sphinx or a scaffold is not in any cell.
        private IEnumerable<VisibleFigure> OnScaffold()
        {
            if (!_overlays.IsWholeCity) yield break;
            var workers = _works.Sphinxes.OnStone().Concat(Turn == 0 ? _works.AbuSimbel.OnScaffold() : []).Concat(_works.Alexandria.OnScaffold());
            if ((_works.Obelisks.OnScaffold() ?? _works.SunTemples.OnScaffold()) is { } onScaffold) workers = workers.Append(onScaffold);
            foreach (var worker in workers.Select(each => each.Turned(_map.Size, Turn)))
                yield return new VisibleFigure(worker.Figure.Id, worker.Image - FirstSprite, worker.Cell.X, worker.Cell.Y, Perch: (worker.X, worker.Y));
        }

        private VisibleCart CartOf(Figure figure)
        {
            var (image, x, y)    = Sides.CartOf(figure, Turn);
            var (archive, index) = Fighters.Find(image, _city.Scenario.Enemy);
            return Sides.IsChariot(figure) ? new VisibleCart(index, x, y, archive, IsBehind: y < 0, IsHarnessed: true)
                : new VisibleCart(index, x - Carts.Left, y - Carts.Raised, archive, IsBehind: Turning.Direction(figure.Facing % Paths.Directions.Length, Turn) != Carts.InFront);
        }

        /// <summary>
        /// The plants of the farms, a cell at a time. Beside a barn each cell fills up before the next one starts, and in the
        /// floodplain they all grow, each one some stages behind the one before.
        /// </summary>
        public IEnumerable<((int X, int Y) At, GameImage Image)> VisibleCrops()
        {
            foreach (var farm in _city.Buildings().Where(b => BuildingCatalog.IsFarm(b.Type) && _overlays.IsKept(b)))
            {
                int grown = farm.Progress / Floodplain.GrowthOfStage;
                if (!_scene.IsOnFloodplain(farm))
                {
                    for (int i = 0; i < Floodplain.Beds.Length; i++)
                        yield return ((farm.X + Floodplain.Beds[i].X, farm.Y + Floodplain.Beds[i].Y), Floodplain.CropInBed(farm.Type, grown, i));
                    continue;
                }
                for (int i = 0; i < farm.Size * farm.Size; i++)
                {
                    var at = (X: farm.X + i % farm.Size, Y: farm.Y + i / farm.Size);
                    if ((_map.TerrainAt(at.X, at.Y) & Terrain.Water) == 0) yield return (at, Floodplain.Crop(farm.Type, grown - i * Floodplain.StagesBehind));
                }
            }
        }

        public IEnumerable<Farmhand> VisibleFarmhands() => _farming.Farmhands().Where(hand => _overlays.IsKept(_city.Building(hand.Farm))).Select(hand => hand with { Side = Turning.Direction(hand.Side, Turn) });

        /// <summary>The ramps and scaffolds of the monuments, each at the cell on the left of its part, and how many layers of blocks are under it.</summary>
        public IEnumerable<((int X, int Y) At, int Layers, RampImage Ramp)> VisibleRamps() =>
            _works.Pyramids.Ramps(Turn).Concat(_works.AbuSimbel.Scaffolds(Turn)).Where(_ => _overlays.IsWholeCity).Select(each => (LeftOf(each.Part), PyramidWorks.LayersUnder(_city, each.Part), each.Ramp));

        /// <summary>How many layers of blocks of a monument are under what the cell shows.</summary>
        public static int LayersUnder(SavedCity city, int x, int y) => city.BuildingAt(x, y) is > 0 and var id ? PyramidWorks.LayersUnder(city, city.Building(id)) : 0;

        /// <summary>The image of a cell of the floodplain with nothing on it.</summary>
        public GameImage LandAt((int X, int Y) at) => _flood.LandAt(at);

        /// <summary>The figures that the minimap marks.</summary>
        public IEnumerable<((int X, int Y) At, MinimapMark Mark)> MinimapMarks() => MinimapFigures.In(_city);

        /// <summary>What the map shows of the city.</summary>
        public Overlay Overlay => _overlays.Current;
        /// <summary>The monuments are at their height, and not flat like other hidden buildings.</summary>
        public bool ShowsMonuments => _overlays.IsWholeCity;
        /// <summary>The images that the overlays put on the ground.</summary>
        public static IEnumerable<GameImage> OverlayImages => Overlays.Images;
        /// <summary>The images that the reeds and the trees get when they are cut or grow back.</summary>
        public static IEnumerable<GameImage> PlantImages => Gathering.PlantImages;
        /// <summary>Changes the overlay, and gives the cells that look different.</summary>
        public IReadOnlyCollection<(int X, int Y)> Choose(Overlay overlay) => _overlays.Choose(overlay);
        /// <summary>The cells that the overlay shows in another way since the last time.</summary>
        public IReadOnlyCollection<(int X, int Y)> TakeOverlayChanges() => _overlays.IsWholeCity ? [] : _overlays.Refresh();
        /// <summary>What the cell draws, or null if another one draws it.</summary>
        public GameImage? ImageAt(int x, int y) => _overlays.ImageAt(x, y);
        /// <summary>What the mouse tells over a cell because of the overlay, or null.</summary>
        public OverlayTip? TipAt(int x, int y) => _map.Contains(x, y) ? _overlays.TipAt(x, y) : null;

        /// <summary>The cells that a building would change if it were built there.</summary>
        public IReadOnlyList<ReachedCell> ReachOf(BuildTool tool, int x, int y) => Reach.Of(_scene, tool, x, y);

        /// <summary>
        /// The roads where those who leave a building would pass if it were built there, together with those that the overlay
        /// already shows if they do the same.
        /// </summary>
        public IReadOnlyList<PatrolledCell> RoundsOf(BuildTool tool, int x, int y) =>
            tool.Kind is not { } kind || Rounds.WalkerFrom(kind.Type) == null ? RoundsOnOverlay()
            : _overlays.IsAboutWalkersOf(kind.Type) ? Rounds.Together(RoundsOnOverlay().Concat(Walked.Of(tool, x, y, _walking.ForcesWalkers)))
            : Walked.Of(tool, x, y, _walking.ForcesWalkers);

        /// <summary>The same for the building that is in a cell.</summary>
        public IReadOnlyList<PatrolledCell> RoundsOf(int x, int y) =>
            _map.Contains(x, y) && _city.BuildingAt(x, y) is not 0 and var id && _city.Building(id) is var building
            && Rounds.WalkerFrom(building.Type) != null && !_overlays.IsAboutWalkersOf(building.Type) ? Walked.Of(building, _walking.ForcesWalkers) : RoundsOnOverlay();

        /// <summary>The same for all the buildings that the overlay is about.</summary>
        public IReadOnlyList<PatrolledCell> RoundsOnOverlay()
        {
            if (_onOverlay is var (overlay, isForced, cells) && (overlay, isForced) == (Overlay, _walking.ForcesWalkers)) return cells;
            cells = Rounds.Together(_city.Buildings().Where(building => building.InUse && _overlays.IsAboutWalkersOf(building.Type)).SelectMany(building => Walked.Of(building, _walking.ForcesWalkers)));
            _onOverlay = (Overlay, _walking.ForcesWalkers, cells);
            return cells;
        }

        /// <summary>The roads or the buildings are others.</summary>
        public void ForgetRounds() => _onOverlay = null;

        private Rounds Walked => _rounds ??= new Rounds(_city, _scene.Models);

        /// <summary>The piles of goods of each building that shows them, at the cell that has its image, and what an overlay puts over the buildings.</summary>
        public IEnumerable<((int X, int Y) At, IReadOnlyList<Pile> Piles)> VisiblePiles() =>
            (from building in _city.Buildings()
            where building.InUse && _overlays.IsKept(building)
            let piles = _map.IsMirrored(building.X, building.Y) ? Piles.Of(building, Turn).Select(pile => pile with { MirroredIn = building.Size }).ToArray() : Piles.Of(building, Turn)
            where piles.Count > 0
            from at in Cells.Square(building.X, building.Y, building.Size)
            where _map.Contains(at.X, at.Y) && _map.IsDrawn(at.X, at.Y)
            select (At: Turning.LeftOf(at.X, at.Y, _map.PieceSize(at.X, at.Y), Turn), Piles: piles)).Concat(_overlays.Marks()).GroupBy(each => each.At)
                .Select(group => (group.Key, (IReadOnlyList<Pile>)group.SelectMany(each => each.Piles).ToArray()));

        /// <summary>The images whose animation is running: fires, and the buildings where someone is at work.</summary>
        /// <remarks>MirroredIn is the size of the building if it is seen as in a mirror, or zero.</remarks>
        public IEnumerable<((int X, int Y) At, GameImage Image, bool HasWorkers, int MirroredIn, ShoreWork? OnShore)> MovingImages() =>
            from building in _city.Buildings()
            where building.InUse && !building.IsHouse && IsMoving(building) && _overlays.IsKept(building)
            from at in Cells.Square(building.X, building.Y, building.Size)
            where _map.Contains(at.X, at.Y) && _map.IsDrawn(at.X, at.Y) && _map.ImageAt(at.X, at.Y) != null
            let image = Turning.Of(_map.ImageAt(at.X, at.Y)!.Value, Turn)
            let onShore = ShoreWork.Of(_city, building, image)
            where onShore != null || !ShoreWork.Has(building.Type)
            select (Turning.LeftOf(at.X, at.Y, _map.PieceSize(at.X, at.Y), Turn), image, building.Workers > 0, _map.IsMirrored(at.X, at.Y) ? building.Size : 0, onShore);

        private bool IsMoving(Building building) => !BuildingCatalog.IsOfMonument(building.Type)
            && (Venues.Has(building.Type) ? HasShow(building)
                : building.Type is BuildingCatalog.BurningRuin or BuildingCatalog.StorageYard || _scene.Models[building.Type].Employees == 0
                    || building.Workers > 0 && (BuildingCatalog.MaterialOf(building.Type) == null || building.Goods > 0 && HasOther(building) || building.Progress > 0));

        /// <summary>Whether someone is performing on this stage. The first stage of the venue has the people and the shows of all of them.</summary>
        private bool HasShow(Building stage) => _scene.StagesOf(stage) is [{ Workers: > 0 } first, ..] && stage.Type switch
        {
            BuildingCatalog.Booth     => first.DaysOfJugglers,
            BuildingCatalog.Bandstand => first.DaysOfMusic,
            _                         => first.DaysOfDance,
        } > 0;

        private static bool HasOther(Building building) => BuildingCatalog.OtherSupplyOf(building.Type) == null || building.OtherGoods > 0;

        /// <summary>The mouse pointer over a cell while the company waits to be told where to go.</summary>
        public OrderPointer PointerFor(CompanyOrders company, int x, int y) => OrderPointers.Of(company, HasEnemyAt(x, y));

        /// <summary>The same for a ship.</summary>
        public OrderPointer PointerFor(ShipOrders ship, int x, int y) => ship.IsWarship
            ? OrderPointers.OfWarship(ship.Current, HasEnemyAt(x, y))
            : OrderPointers.OfTransport(ship.Current, ship.Aboard != null, _army.CompanyAt(x, y) != null, (_map.TerrainAt(x, y) & Terrain.Water) == 0);

        private bool HasEnemyAt(int x, int y) => _city.FiguresAt(x, y).Any(figure => !figure.IsHidden && figure.Action != Combat.Dying
            && (Fighters.IsEnemy(figure.Type) || Fleets.Has(figure.Type) || Beasts.Has(figure.Type)));

        /// <summary>What is always heard with this cell in the middle of the view.</summary>
        public string? BackgroundAt(int x, int y) => CitySounds.BackgroundAt(_city, x, y);
        /// <summary>What may be heard now and then from the cell.</summary>
        public string? SpotSoundAt(int x, int y) => CitySounds.SpotAt(_city, x, y, System.Random.Shared.Next);
        /// <summary>The answer of the building to a click.</summary>
        public string? AskedSoundAt(int x, int y) => CitySounds.AskedAt(_city, x, y);
        /// <summary>The voice of an animal that the player asks about.</summary>
        public static string? AnimalSound(int type) => CitySounds.Of(type, Cry.Click, System.Random.Shared.Next);
    }
}
