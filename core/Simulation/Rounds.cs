using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// A cell of road, how many times those who leave the building pass there in the four rounds, and whether it is
    /// where they come out or where they go back in.
    /// </summary>
    public readonly record struct PatrolledCell(int X, int Y, int Times, bool IsExit, bool IsEntrance);

    /// <summary>
    /// Where those who leave a building go, to show also before it is there. The building sends them to each side in turn, and
    /// the way they take depends only on the roads, so they walk the four rounds in a city with nobody else.
    /// </summary>
    internal class Rounds
    {
        public const int Sides = 4;

        private readonly CityMap _map;
        private readonly SavedCity _deserted;
        private readonly Walking _walking;

        public Rounds(SavedCity city, BuildingModels models)
        {
            _map      = city.Map;
            _deserted = city.Deserted();
            _walking  = new Walking(new CityScene(_deserted, models, new Random(0)));
        }

        /// <param name="isForced">They go around their block.</param>
        public IReadOnlyList<PatrolledCell> Of(BuildTool tool, int x, int y, bool isForced)
        {
            if (tool.Kind is not { } kind || TempleComplex.Has(kind.Type) || RoundFrom(kind.Type) is not var (figure, length, roaming)) return [];
            var (at, size) = ((X: x, Y: y), kind.Size);
            if (Venues.Has(kind.Type))
            {
                var stage = (Venues.Plan(kind.Type, (column, row) => HasRoad(x + column, y + row)) ?? Venues.Usual(kind.Type)).First(piece => piece.Stage != 0);
                (at, size) = ((x + stage.X, y + stage.Y), stage.Size);
            }
            if (Paths.RoadBeside(_map, at.X, at.Y, size, Paths.RoadNetworks(_map)) is not { } road) return [];

            var building = new Building(new byte[2 * Building.RecordSize], 1);
            building.Create(kind.Type, at.X, at.Y, size, _map);
            building.Road = road;
            return Of(building, figure, length, roaming, isForced);
        }

        /// <summary>For one that is there.</summary>
        public IReadOnlyList<PatrolledCell> Of(Building building, bool isForced)
        {
            if (TempleComplex.Has(building.Type) || RoundFrom(building.Type) is not var (figure, length, roaming)) return [];
            // It only learns its road at the end of the day.
            var road = HasRoad(building.Road.X, building.Road.Y) ? building.Road : Paths.RoadBeside(_map, building.X, building.Y, building.Size, Paths.RoadNetworks(_map));
            if (road is not { } door) return [];
            var copy = new Building(new byte[2 * Building.RecordSize], 1);
            copy.Create(building.Type, building.X, building.Y, building.Size, _map);
            copy.Road = door;
            return Of(copy, figure, length, roaming, isForced);
        }

        private IReadOnlyList<PatrolledCell> Of(Building building, int figure, int length, FigureAction roaming, bool isForced)
        {
            _walking.ForcesWalkers = isForced;
            var cells = new List<PatrolledCell>();
            for (int round = 0; round < Sides; round++)
            {
                if (_walking.Appear(figure, building.Road, roaming) is not { } walker) return [];
                _walking.StartRound(walker, building, length);
                cells.Add(new PatrolledCell(walker.At.X, walker.At.Y, 1, IsExit: true, IsEntrance: false));
                var last = walker.At;
                while (_walking.Patrol(walker, building, roaming))
                {
                    if (walker.At == last) continue;
                    last = walker.At;
                    cells.Add(new PatrolledCell(last.X, last.Y, 1, false, false));
                }
                if (walker.At == (walker.Action == roaming ? building.Road : walker.Destination)) cells.Add(new PatrolledCell(last.X, last.Y, 0, false, IsEntrance: true));
                _deserted.FigureStore.Delete(walker);
            }
            return Together(cells);
        }

        /// <summary>The rounds of many buildings in one.</summary>
        public static IReadOnlyList<PatrolledCell> Together(IEnumerable<PatrolledCell> cells) =>
            cells.GroupBy(cell => (cell.X, cell.Y)).Select(same => new PatrolledCell(same.Key.X, same.Key.Y,
                same.Sum(cell => cell.Times), same.Any(cell => cell.IsExit), same.Any(cell => cell.IsEntrance))).ToArray();

        /// <summary>Who leaves a building of this type to wander, or null.</summary>
        public static int? WalkerFrom(int type) => TempleComplex.Has(type) ? null : RoundFrom(type)?.Figure;

        private static (int Figure, int Length, FigureAction Roaming)? RoundFrom(int type) =>
            type == BuildingCatalog.Bazaar ? (Food.Trader, Food.TraderLength, FigureAction.Roaming) : Services.RoundFrom(type);

        private bool HasRoad(int x, int y) => _map.Contains(x, y) && (_map.TerrainAt(x, y) & Terrain.Road) != 0;
    }
}
