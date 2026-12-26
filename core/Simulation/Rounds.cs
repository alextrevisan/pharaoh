using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A cell of road, and in how many of the four rounds whoever leaves the building passes there.</summary>
    public readonly record struct PatrolledCell(int X, int Y, int Times);

    /// <summary>
    /// Where those who leave a building would go, to show before it is there. The building sends them to each side in turn, and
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

        /// <param name="isForced">Water carriers go around their block.</param>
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
            var times = new Dictionary<(int X, int Y), int>();
            for (int round = 0; round < Sides; round++)
            {
                if (_walking.Appear(figure, road, roaming) is not { } walker) return [];
                if (isForced && kind.Type == BuildingCatalog.WaterSupply) _walking.StartCircuit(walker, building);
                else _walking.StartRoaming(walker, building, length);
                var passed = new HashSet<(int X, int Y)>();
                do passed.Add(walker.At);
                while (_walking.Patrol(walker, building, roaming));
                _deserted.DeleteFigure(walker);
                foreach (var cell in passed) times[cell] = times.GetValueOrDefault(cell) + 1;
            }
            return times.Select(each => new PatrolledCell(each.Key.X, each.Key.Y, each.Value)).ToArray();
        }

        private static (int Figure, int Length, FigureAction Roaming)? RoundFrom(int type) =>
            type == BuildingCatalog.Bazaar ? (Food.Trader, Food.TraderLength, FigureAction.Roaming) : Services.RoundFrom(type);

        private bool HasRoad(int x, int y) => _map.Contains(x, y) && (_map.TerrainAt(x, y) & Terrain.Road) != 0;
    }
}
