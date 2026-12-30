using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement
{
    /// <summary>What is cleared from the map: buildings, bridges, roads and trees, and what is left where they were.</summary>
    internal sealed class Clearing(Construction site)
    {
        private const int YardSize = 3;

        private readonly CityMap _original = site.Map.Copy();
        private readonly Dictionary<(int X, int Y), IReadOnlyCollection<(int X, int Y)>?> _monuments = new(); // seen by this preview

        /// <summary>See <see cref="Construction.Doubt"/>.</summary>
        public Doubt Doubt { get; private set; }

        /// <summary>See <see cref="Construction.Doomed"/>.</summary>
        public HashSet<(int X, int Y)> Doomed { get; } = new();

        /// <summary>Someone stands on a bridge that would be cleared.</summary>
        public bool IsBridgeBusy { get; private set; }

        /// <summary>Clears what is in a rectangle and adds up its price.</summary>
        /// <param name="allowed">See <see cref="Construction.Preview"/>.</param>
        public BuildResult Clear((int X, int Y) from, (int X, int Y) to, Doubt? allowed)
        {
            var cells = site.Rectangle(from, to).Where(at => site.Map.Contains(at.X, at.Y)).ToArray();
            Doubt = cells.Select(DoubtAbout).Where(doubt => doubt != Doubt.None).DefaultIfEmpty().Min();
            bool isFixed = cells.Any(at => site.Rules.IsIndestructible(at.X, at.Y));
            if (allowed is { } only) cells = cells.Where(at => DoubtAbout(at) is var doubt && (doubt == Doubt.None || doubt == only)).ToArray();
            // Each building is paid for once, whatever its size.
            var seen = new HashSet<(int X, int Y)>();
            foreach (var whole in cells.Where(at => CanClear(at) && !site.Rules.IsIndestructible(at.X, at.Y)).Select(at => seen.Contains(at) ? [] : Take(at)).ToArray())
            {
                foreach (var at in whole) ClearCell(at);
                Doomed.UnionWith(whole);
                if (whole.Length > 0) site.Cost += site.Models.ClearCost;
            }
            foreach (var at in cells.Where(at => site.Map.BridgeAt(at.X, at.Y) != 0)) ClearBridge(at);
            return site.Draft.IsEmpty && isFixed ? BuildResult.Indestructible : BuildResult.Done;

            (int X, int Y)[] Take((int X, int Y) at)
            {
                var whole = Whole(at).ToArray();
                seen.UnionWith(whole);
                return whole;
            }
        }

        /// <summary>Nothing is being cleared any more.</summary>
        public void Reset()
        {
            Doomed.Clear();
            IsBridgeBusy = false;
            Doubt = Doubt.None;
            _monuments.Clear();
        }

        /// <summary>See <see cref="Construction.BuildingAt"/>.</summary>
        public IReadOnlyCollection<(int X, int Y)> BuildingAt(int x, int y)
        {
            if (!site.Map.Contains(x, y)) return [];
            if (site.Map.BridgeAt(x, y) != 0) return Bridges.Whole(site.Map, (x, y)).ToArray();
            if ((site.Map.TerrainAt(x, y) & (Terrain.Building | Terrain.Gate)) == 0) return [];
            _monuments.Clear(); // they may have changed since the last preview
            return Whole((x, y)).ToArray();
        }

        /// <summary>A bridge goes whole and for the price of one cell, unless there is someone on it.</summary>
        private void ClearBridge((int X, int Y) at)
        {
            var bridge = Bridges.Whole(site.Map, at);
            bool isBusy = bridge.Any(cell => site.Rules.IsOccupied(cell.X, cell.Y));
            IsBridgeBusy |= isBusy;
            if (isBusy) return;
            Doomed.UnionWith(bridge);
            foreach (var cell in bridge)
            {
                var water = site.Map.CellAt(cell.X, cell.Y);
                site.Draft.Write(cell, water with { Terrain = water.Terrain & ~Terrain.Road, Bridge = 0 }, remember: true);
            }
            site.Cost += site.Models.ClearCost;
        }

        private IReadOnlyCollection<(int X, int Y)>? MonumentOf((int X, int Y) at)
        {
            if (_monuments.TryGetValue(at, out var known)) return known;
            var cells = site.Rules.MonumentAt(at.X, at.Y);
            foreach (var each in cells ?? [at]) _monuments[each] = cells;
            return cells;
        }

        private Doubt DoubtAbout((int X, int Y) at) =>
            site.Rules.IsIndestructible(at.X, at.Y) ? Doubt.None
            : MonumentOf(at) != null ? Doubt.Monument
            : TempleComplex.Find(site.Map, at.X, at.Y) != null ? Doubt.TempleComplex
            : Forts.Find(site.Map, at.X, at.Y) != null ? Doubt.Fort
            : site.Map.BridgeAt(at.X, at.Y) != 0 ? Doubt.Bridge
            : Doubt.None;

        private bool CanClear((int X, int Y) at)
        {
            if (MonumentOf(at) != null) return true;
            var rest = site.Map.TerrainAt(at.X, at.Y) & ~(Ground.Kept | Terrain.Ditch);
            if ((rest & (Terrain.Wall | Terrain.Gate)) != 0) return true;
            if (rest == 0) return Ditches.Has(site.Map, at);
            return rest switch
            {
                Terrain.Tree or Terrain.Rubble or Terrain.Garden => true,
                Terrain.Road     => site.IsPlainRoad(at) || Beautification.IsPlaza(site.Map.ImageAt(at.X, at.Y)),
                Terrain.Building | Terrain.Water => Shore.Find(site.Map.ImageAt(at.X, at.Y)) != null || Lifts.Find(site.Map.ImageAt(at.X, at.Y)) != null,
                Terrain.Building | Terrain.Road or Terrain.Building | Terrain.Garden => Venues.Find(site.Map, at.X, at.Y) != null || site.Map.IsRoadblock(at.X, at.Y),
                Terrain.Building => site.Map.ImageAt(at.X, at.Y) is { } image && (image == Construction.Lot || HouseImages.Contains(image) || BuildingCatalog.DrawnWith(image) != null
                    || TowerOf(at) != null || Forts.Find(site.Map, at.X, at.Y) != null || TempleComplex.Find(site.Map, at.X, at.Y) != null || Venues.Find(site.Map, at.X, at.Y) != null),
                _                => false,
            };
        }

        private void ClearCell((int X, int Y) at)
        {
            if ((site.Map.TerrainAt(at.X, at.Y) & (Terrain.Building | Terrain.Road | Terrain.Gate)) == (Terrain.Building | Terrain.Road))
            {
                site.Draft.Write(at, new CityCell(site.Map.NumberOf(Construction.RoadFor(site.Map, at)), CityMap.SingleCell, site.Map.TerrainAt(at.X, at.Y) & ~Terrain.Building), remember: true);
                return;
            }
            var original = _original.CellAt(at.X, at.Y);
            if ((site.Map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) == Terrain.Water)
            {
                site.Draft.Write(at, (original.Terrain & (Terrain.Water | Terrain.Building | Terrain.OpenSite)) == Terrain.Water ? original : Shore.WaterAt(site.Map, at), remember: true);
                return;
            }
            var kept = site.Map.TerrainAt(at.X, at.Y) & Ground.Kept;
            // The floodplain is what its mud and grass are now.
            bool isPlain = (kept & Terrain.Floodplain) != 0;
            // Ground that was there when the map opened goes back to what it was.
            var land = isPlain ? site.Rules.LandAt(at) : null;
            if (land == null && Construction.HasNothing(original.Terrain) && original.Edge == CityMap.SingleCell)
            {
                site.Draft.Write(at, original, remember: true);
                return;
            }
            var image = isPlain ? land ?? Floodplain.Dry(site.Rules.FertilityAt(at.X, at.Y) ?? 100, site.Map.RandomAt(at.X, at.Y), 0) : Ground.For(site.Map, at);
            site.Draft.Write(at, new CityCell(site.Map.NumberOf(image), CityMap.SingleCell, kept), remember: true);
        }

        /// <summary>A building is cleared whole, even if only one of its cells is touched.</summary>
        private IEnumerable<(int X, int Y)> Whole((int X, int Y) at) =>
            MonumentOf(at) is { } monument ? monument
            : Venues.Find(site.Map, at.X, at.Y) is { } venue ? Venues.CellsOf(venue.Type).Select(cell => (venue.X + cell.X, venue.Y + cell.Y))
            : TempleComplex.Find(site.Map, at.X, at.Y) is { } complex ? TempleComplex.CellsOf(complex.IsStanding).Select(cell => (complex.X + cell.X, complex.Y + cell.Y))
            : Forts.Find(site.Map, at.X, at.Y) is { } fort ? Forts.Cells.Select(cell => (fort.X + cell.X, fort.Y + cell.Y))
            : TowerOf(at) is { } tower ? site.Rectangle(tower, (tower.X + YardSize - 1, tower.Y + YardSize - 1))
            : Gatehouse.Find(site.Map, at.X, at.Y) is { } gate ? Gatehouse.CellsOf(gate.IsTurned).Select(cell => (gate.X + cell.X, gate.Y + cell.Y))
            : (site.Map.TerrainAt(at.X, at.Y) & Terrain.Building) != 0 ? site.Draft.PieceAt(at) : [at];

        /// <summary>Where the tower is, if the cell belongs to a storage yard.</summary>
        private (int X, int Y)? TowerOf((int X, int Y) at)
        {
            foreach (var (x, y) in site.Rectangle((at.X - YardSize + 1, at.Y - YardSize + 1), at))
                if (BuildingCatalog.DrawnWith(site.Map.ImageAt(x, y))?.Type == BuildingCatalog.StorageYard) return (x, y);
            return null;
        }
    }
}
