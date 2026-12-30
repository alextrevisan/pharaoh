using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement.Rules;
using Pharaoh.Core.Simulation;

namespace Pharaoh.Core.Placement
{
    /// <summary>Ferries come in pairs. The first landing waits for the one on the other bank, and the second pays for both.</summary>
    internal sealed class FerryPair(Construction site)
    {
        /// <summary>The landing that waits, and what its cells were like if it is new.</summary>
        public ((int X, int Y) At, int Side, Dictionary<(int X, int Y), CityCell> Before)? First { get; set; }

        /// <summary>The one the preview puts, or the one that was there. Null if there cannot be any.</summary>
        public (int X, int Y)? Landing { get; set; }

        /// <summary>The corners of where the landing on the other bank might be, while it is waited for.</summary>
        public (int X, int Y)[] OtherBanks => First is { } first ? BanksFor(BuildingCatalog.Find(BuildingCatalog.Ferry)!, first.At, first.Side) : [];

        /// <summary>A landing is being shown, or there may be one there.</summary>
        public bool MayLand(BuildingKind kind, (int X, int Y) at, (int X, int Y)[] cells) =>
            Landing != null || HasOtherBank(kind, site.Rules.LoneFerryAt(at.X, at.Y) ?? at) && !cells.Any(cell => site.Rules.IsOccupied(cell.X, cell.Y));

        /// <summary>Puts a landing on the draft, or takes the one that is there and has no pair.</summary>
        public BuildResult Place(BuildingKind kind, (int X, int Y) at, (int X, int Y)[] cells)
        {
            if (site.Rules.LoneFerryAt(at.X, at.Y) is { } old)
            {
                if (!HasOtherBank(kind, old)) return BuildResult.NoOtherBank;
                Landing = old;
            }
            else if (Shore.SideAt(site.Map, at.X, at.Y, kind.Size) is not { } side) return BuildResult.WrongSite;
            else if (!IsFreeShore(kind, at) || cells.Any(cell => site.Rules.IsOccupied(cell.X, cell.Y))) return BuildResult.Blocked;
            else if (!HasOtherBank(kind, at)) return BuildResult.NoOtherBank;
            else
            {
                ShoreRule.Put(site, cells, Shore.ImageOf(kind.Type, side), kind.Size);
                Landing = at;
            }
            site.Cost = First != null ? site.Models[kind.Type].Cost : 0;
            return BuildResult.Done;
        }

        private (int X, int Y)[] BanksFor(BuildingKind kind, (int X, int Y) at, int side) =>
            FerryLanes.Opposite(site.Map, at, side).Where(other => site.Rules.LoneFerryAt(other.X, other.Y) == other || IsFreeShore(kind, other)).ToArray();

        /// <summary>Which side of a landing has the water, there already or yet to be.</summary>
        private int? SideOf(BuildingKind kind, (int X, int Y) at) =>
            Shore.Find(site.Map.Contains(at.X, at.Y) ? site.Map.ImageAt(at.X, at.Y) : null) is { Type: BuildingCatalog.Ferry } landing ? landing.Side
                : IsFreeShore(kind, at) ? Shore.SideAt(site.Map, at.X, at.Y, kind.Size) : null;

        private bool IsFreeShore(BuildingKind kind, (int X, int Y) at) => Shore.SideAt(site.Map, at.X, at.Y, kind.Size) != null
            && site.Rectangle(at, (at.X + kind.Size - 1, at.Y + kind.Size - 1)).All(cell => ShoreRule.HasNothing(site.Map.TerrainAt(cell.X, cell.Y)));

        /// <summary>People could cross from there: to the landing that waits, or to some place on the other bank.</summary>
        private bool HasOtherBank(BuildingKind kind, (int X, int Y) at)
        {
            if (SideOf(kind, at) is not { } side) return false;
            if (First is { } first)
                return first.At != at && FerryLanes.Opposite(site.Map, first.At, first.Side).Contains(at) && FerryLanes.Between(site.Map, first.At, at) != null;
            if (Shore.BerthOf(site.Map, at.X, at.Y, kind.Size) is not { } berth) return false;
            var reached = Paths.DistancesFrom(site.Map, berth, site.Map.CanSail);
            return BanksFor(kind, at, side).Any(other => Shore.BerthOf(site.Map, other.X, other.Y, kind.Size) is { } there && reached[there.X, there.Y] > 0
                && FerryLanes.Between(site.Map, at, other) != null);
        }
    }
}
