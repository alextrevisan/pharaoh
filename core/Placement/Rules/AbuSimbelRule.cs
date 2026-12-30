using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement.Rules
{
    /// <summary>Abu Simbel goes in a cliff, with its terrace on the open ground before it.</summary>
    internal sealed class AbuSimbelRule : PlacementRule
    {
        // The cells come part by part.
        private static readonly int FirstOfTerrace = AbuSimbel.Parts.Take(AbuSimbel.Terrace).Sum(part => part.Size * part.Size),
            AfterTerrace = FirstOfTerrace + AbuSimbel.Parts[AbuSimbel.Terrace].Size * AbuSimbel.Parts[AbuSimbel.Terrace].Size;

        public override bool Handles(BuildingKind kind) => kind.Type == AbuSimbel.Type;

        public override bool[] FreeCells(Construction site, BuildTool tool, int x, int y) => FreeWhere(site, tool, Construction.CellsOf(tool, x, y),
            (at, i) => IsOnTerrace(i) ? Construction.HasNothing(site.Map.TerrainAt(at.X, at.Y)) : Cliffs.Has(site.Map, at.X, at.Y));

        public override BuildResult Place(Construction site, BuildTool tool, (int X, int Y) north)
        {
            if (!IsFree(site, tool, north))
                return Construction.CellsOf(tool, north.X, north.Y).Where((_, i) => !IsOnTerrace(i)).All(at => Cliffs.Has(site.Map, at.X, at.Y)) ? BuildResult.NoWayIn : BuildResult.NotInCliff;
            for (int i = 0; i < AbuSimbel.Parts.Count; i++)
                site.Draft.PutSquare((north.X + AbuSimbel.Parts[i].X, north.Y + AbuSimbel.Parts[i].Y), AbuSimbel.Parts[i].Size, AbuSimbel.ImageOf(i, 0), Terrain.Building);
            return BuildResult.Done;
        }

        private static bool IsOnTerrace(int cell) => cell >= FirstOfTerrace && cell < AfterTerrace;
    }
}
