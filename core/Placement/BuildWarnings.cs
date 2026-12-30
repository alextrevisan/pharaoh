using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Placement
{
    /// <summary>What the player is told after building, and whether the tool is put away.</summary>
    public static class BuildWarnings
    {
        /// <param name="Line">In the text section of the warnings.</param>
        /// <param name="Fallback">In English, for when the game has no text.</param>
        public readonly record struct Warning(int Line, string Fallback);

        /// <summary>Null if there is nothing to say: it was done, it cannot be destroyed, or clearing found nothing to clear.</summary>
        public static Warning? For(BuildResult result, BuildTool? tool) => result switch
        {
            BuildResult.Blocked                  => tool == BuildTool.Clear ? null : new(0, "Must build on cleared land"),
            BuildResult.OutOfCredit              => new(1, "Out of credit!"),
            BuildResult.PlotsTooFar              => new(60, "Some plots are too far from a road"),
            BuildResult.NoRoad                   => tool?.Kind is { IsShrine: true }
                ? new(205, "Shrines must be within two spaces of a road to affect the city") : new(9, "This building needs road access"),
            BuildResult.WrongSite                => ForSite(tool?.Kind),
            BuildResult.OnlyOne                  => new(2, "You can only have one building of this type"),
            BuildResult.NoPalace                 => new(87, "Your city cannot collect taxes without a Palace."),
            BuildResult.TooManyForts             => new(50, "Your army has its full complement of Forts"),
            BuildResult.TooManyDocks             => new(204, "You may only have 10 docks active at once"),
            BuildResult.TooManyWarshipWharves    => new(82, "Your city has its full complement of Warship Wharves"),
            BuildResult.NoRiver                  => new(54, "This inland lake has no access to the sea."),
            BuildResult.BusyBridge               => new(53, "Can't demolish Bridge with people on it"),
            BuildResult.NeedsOtherBank           => new(65, "Please place the other Ferry Landing"),
            BuildResult.NoOtherBank              => new(66, "There is no valid spot for this Ferry Landing"),
            BuildResult.NoWall                   => new(39, "Must be next to a Wall to send out a patrol"),
            BuildResult.ObeliskUnderWay          => new(86, "You may only build one obelisk at a time"),
            BuildResult.NoGraniteForSmallObelisk => new(83, "You need 100 blocks of granite to build a small obelisk"),
            BuildResult.NoGraniteForLargeObelisk => new(84, "You need 200 blocks of granite to build a large obelisk"),
            BuildResult.SunTempleUnderWay        => new(89, "You can only have one sun temple under construction at a time"),
            BuildResult.NoSandstoneForSunTemple  => new(88, "You need 220 blocks of sandstone to build a sun temple"),
            BuildResult.NoSandstoneForMausoleum  => new(188, "You need 240 blocks of sandstone to build a mausoleum"),
            BuildResult.NoWayToWater             => new(212, "Monument's causeway must lead to water"),
            BuildResult.NotInCliff               => new(247, "Must build entirely over rocks"),
            BuildResult.NoWayIn                  => new(0, "Must build on cleared land"),
            BuildResult.NoComplex                => new(71, "You must build a Temple Complex first"),
            BuildResult.NotOnComplex             => new(73, "You must place Oracles and Altars on a Temple Complex."),
            BuildResult.HasUpgrade               => new(72, "A Temple Complex can have only one Oracle and one Altar."),
            _                                    => null,
        };

        /// <summary>A temple complex, what is added to it and the monuments are built one at a time.</summary>
        public static bool PutsToolAway(BuildResult result, BuildTool? tool) => result == BuildResult.Done && tool?.Kind?.Type is { } built
            && (TempleComplex.Has(built) || TempleComplex.IsUpgrade(built) || MonumentPlan.OfType(built) != null || built is SunTemple.Type or Sphinx.Type or AbuSimbel.Type
                || Obelisk.OfType(built) != null || Mausoleum.OfType(built) != null || RoyalTomb.OfType(built) != null || AlexandrianMonument.OfType(built) != null);

        // Marshland is also what is said of a tool with no kind.
        private static Warning ForSite(BuildingKind? kind) => kind?.Site switch
        {
            Site.Groundwater                                                 => new(74, "This structure needs groundwater. Build on a grassy area."),
            Site.NearWater                                                   => new(19, "Build Clay Pits close to water"),
            Site.NearRock or Site.NearAnyRock or Site.NearOre                => new(20, "Build this next to rocky areas"),
            Site.Farmland                                                    => new(18, "Build farms on meadow (look for yellow grass)"),
            Site.Road                                                        => new(64, "You can only build Roadblocks on roads"),
            Site.Crossing when kind.Type == BuildingCatalog.FestivalSquare   => new(213, "Build the Festival Square over a road intersection"),
            Site.Crossing                                                    => new(75, "You must place this entertainment venue over an intersection."),
            Site.ThickWall                                                   => new(47, "You can only build Towers on thick Walls"),
            Site.NearTrees                                                   => new(21, "Build Wood Cutters next to trees"),
            Site.Shore or Site.Bank or Site.River                            => new(23, "Scout along the river to find a suitable site"),
            _                                                                => new(56, "Build Reed Gatherers near marshland."),
        };
    }
}
