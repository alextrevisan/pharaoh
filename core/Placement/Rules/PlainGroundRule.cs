using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>What no other rule handles: buildings on open ground, some of which must have something near them.</summary>
    internal sealed class PlainGroundRule : PlacementRule
    {
        // Rocks with metal.
        private const int FirstOre = 563, LastOre = 576;

        public override bool Handles(BuildingKind kind) => true;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) => AreFree(site, tool, x, y);

        public override BuildResult? WhyNot(Construction site, BuildTool tool, int x, int y) => Suits(site, tool.Kind!.Site, Construction.CellsOf(tool, x, y).ToArray()) ? null : BuildResult.WrongSite;

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!IsFree(site, tool, north)) return BuildResult.Blocked;
            if (WhyNot(site, tool, north.X, north.Y) is { } reason) return reason;
            if (TempleComplex.Has(tool.Kind!.Type)) PlaceComplex(site, tool, north);
            else if (Forts.Has(tool.Kind.Type))
            {
                site.Draft.PutSquare(north, Forts.Size, Forts.Image, Terrain.Building);
                site.Draft.PutSquare((north.X + Forts.ToGround.X, north.Y + Forts.ToGround.Y), Forts.GroundSize, Forts.GroundImage, Terrain.Building);
            }
            else PlaceSquare(site, tool, north);
            return DoneFor(site, tool.Kind);
        }

        public override IEnumerable<(int X, int Y, GameImage Image, int Size)> GhostOf(Construction site, BuildTool tool, int x, int y)
        {
            var kind = tool.Kind!;
            if (kind.Type == BuildingCatalog.StorageYard)
                return site.Rectangle((0, 0), (kind.Size - 1, kind.Size - 1), isInside: false).Select(at => (at.X, at.Y, at == (0, 0) ? kind.Image : StorageImages.Free, 1));
            if (TempleComplex.Has(kind.Type))
            {
                int god = kind.Type - BuildingCatalog.FirstComplex;
                return TempleComplex.YardOf(god, tool.IsTurned).Select(cell => (cell.X, cell.Y, cell.Image, 1))
                    .Concat(Enumerable.Range(0, TempleComplex.Halls).Select(hall => (hall, at: TempleComplex.HallAt(hall, tool.IsTurned)))
                        .Select(each => (each.at.X, each.at.Y, TempleComplex.HallOf(god, each.hall, tool.IsTurned, 0), TempleComplex.HallSize)))
                    .OrderBy(piece => piece.Item1 + piece.Item2 + piece.Item4 - 1);
            }
            if (Forts.Has(kind.Type)) return [(Forts.ToGround.X, Forts.ToGround.Y, Forts.GroundImage, Forts.GroundSize), (0, 0, Forts.Image, Forts.Size)];
            return [(0, 0, ImageOf(site, kind, (x, y)), kind.Size)];
        }

        private static void PlaceSquare(Construction site, BuildTool tool, (int X, int Y) north)
        {
            var kind  = tool.Kind!;
            var cells = Construction.CellsOf(tool, north.X, north.Y).ToArray();
            foreach (var at in cells)
                if (kind.Type == BuildingCatalog.StorageYard) site.Draft.Place(at, Terrain.Building, at == north ? kind.Image : StorageImages.Free);
                else site.Draft.Place(at, Terrain.Building, ImageOf(site, kind, north), CityMap.EdgeOf(at.X - north.X, at.Y - north.Y, kind.Size));
            if (tool.IsMirrored) site.Map.Mirror(cells);
        }

        private static void PlaceComplex(Construction site, BuildTool tool, (int X, int Y) north)
        {
            int god = tool.Kind!.Type - BuildingCatalog.FirstComplex;
            site.Map.Complex = GameImage.Complexes[god];
            foreach (var (x, y, image) in TempleComplex.YardOf(god, tool.IsTurned)) site.Draft.Place((north.X + x, north.Y + y), Terrain.Building, image);
            for (int hall = 0; hall < TempleComplex.Halls; hall++)
            {
                var (x, y) = TempleComplex.HallAt(hall, tool.IsTurned);
                site.Draft.PutSquare((north.X + x, north.Y + y), TempleComplex.HallSize, TempleComplex.HallOf(god, hall, tool.IsTurned, 0), Terrain.Building);
            }
        }

        // The soil of a farm shows how fertile its cells are.
        private static GameImage ImageOf(Construction site, BuildingKind kind, (int X, int Y) north) =>
            !BuildingCatalog.IsFarm(kind.Type) ? kind.Image
            : !Construction.IsOnFloodplain(site.Map, north, kind.Size) ? Floodplain.Farmyard(isIrrigated: false)
            : Floodplain.Soil(Cells.Square(north.X, north.Y, kind.Size)
                .Select(at => site.Map.Contains(at.X, at.Y) ? site.Rules.FertilityAt(at.X, at.Y) ?? 100 : 100).ToArray());

        private static bool Suits(Construction site, Site needed, (int X, int Y)[] cells)
        {
            var (north, south) = (cells[0], cells[^1]);
            return needed switch
            {
                Site.Groundwater => cells.All(at => Has(at, Terrain.Groundwater)),
                Site.NearWater   => Around(2).Any(at => Has(at, Terrain.Water)),
                Site.NearRock    => Around(1).Any(at => Has(at, Terrain.Rock) && !IsOre(at)),
                Site.NearAnyRock => Around(1).Any(at => Has(at, Terrain.Rock)),
                Site.NearOre     => Around(1).Any(at => Has(at, Terrain.Rock) && IsOre(at)),
                Site.NearTrees   => Around(1).Any(at => Has(at, Terrain.Tree)),
                Site.NearMarsh   => Around(1).Any(at => Has(at, Terrain.Marsh)),
                Site.Farmland    => Around(1).Any(at => Has(at, Terrain.Meadow | Terrain.Floodplain)),
                _                => true,
            };

            IEnumerable<(int X, int Y)> Around(int reach) => site.Rectangle((north.X - reach, north.Y - reach), (south.X + reach, south.Y + reach));
            bool Has((int X, int Y) at, Terrain what) => (site.Map.TerrainAt(at.X, at.Y) & what) != 0;
            bool IsOre((int X, int Y) at) => site.Map.ImageAt(at.X, at.Y) is { Archive: "Pharaoh_Terrain", Index: >= FirstOre and <= LastOre };
        }
    }
}
