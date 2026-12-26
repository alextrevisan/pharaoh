using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>One line of a building menu: a building or, if it has items, another menu.</summary>
    public sealed record MenuEntry(int Type, IReadOnlyList<int> Items);

    /// <summary>What each category of the panel offers, in the order of the original.</summary>
    public static class BuildingMenu
    {
        public const int Housing = 0, Roads = 1, ClearLand = 2, Categories = 12;

        // The names of these menus are among the names of the buildings, with these numbers.
        private const int WaterCrossings = 52, Farms = 2, RawMaterials = 3, Guilds = 4, Beautification = 91, Monuments = 48, Temples = 96, Complexes = 97, Shrines = 150, Soldiers = Forts.Fort, Defenses = 176;

        private static readonly MenuEntry[][] Menus =
        [
            [], [], [],
            [Menu(Farms, BuildingCatalog.GrainFarm, BuildingCatalog.LettuceFarm, BuildingCatalog.ChickpeaFarm, BuildingCatalog.PomegranateFarm,
                BuildingCatalog.FigFarm, BuildingCatalog.BarleyFarm, BuildingCatalog.FlaxFarm, BuildingCatalog.HennaFarm), One(BuildingCatalog.WaterLift), One(BuildingCatalog.Ditch), One(BuildingCatalog.CattleRanch), One(BuildingCatalog.HuntingLodge), One(BuildingCatalog.FishingWharf), One(BuildingCatalog.WorkCamp)],
            [Menu(RawMaterials, BuildingCatalog.WoodCutter, BuildingCatalog.ClayPit, BuildingCatalog.StoneQuarry, BuildingCatalog.LimestoneQuarry, BuildingCatalog.GraniteQuarry,
                BuildingCatalog.SandstoneQuarry, BuildingCatalog.ReedGatherer, BuildingCatalog.GemMine, BuildingCatalog.GoldMine, BuildingCatalog.CopperMine), One(BuildingCatalog.Jeweler), One(BuildingCatalog.Potter), One(BuildingCatalog.Brewery), One(BuildingCatalog.Weaver), One(203), One(BuildingCatalog.Brickworks), One(BuildingCatalog.Shipwright), One(BuildingCatalog.LampMaker), One(BuildingCatalog.PaintMaker),
                Menu(Guilds, BuildingCatalog.CarpentersGuild, BuildingCatalog.StonemasonsGuild, BuildingCatalog.BricklayersGuild, BuildingCatalog.ArtisansGuild)],
            [One(BuildingCatalog.Granary), One(BuildingCatalog.Bazaar), One(BuildingCatalog.StorageYard), One(BuildingCatalog.Dock)],
            [One(BuildingCatalog.Booth), One(BuildingCatalog.Bandstand), One(BuildingCatalog.Pavilion), One(BuildingCatalog.SenetHouse), One(BuildingCatalog.JugglerSchool), One(BuildingCatalog.Conservatory), One(BuildingCatalog.DanceSchool), One(BuildingCatalog.Zoo)],
            [Menu(Shrines, 140, 141, 142, 143, 144), Menu(Temples, 60, 61, 62, 63, 64), Menu(Complexes, 65, 66, 67, 68, 69, TempleComplex.Altar, TempleComplex.Oracle), Menu(Monuments, [.. MonumentPlan.All.Select(plan => plan.Type), .. Obelisk.All.Select(obelisk => obelisk.Type), SunTemple.Type, Sphinx.Type, .. Mausoleum.All.Select(mausoleum => mausoleum.Type), .. RoyalTomb.All.Select(tomb => tomb.Type), AbuSimbel.Type, .. AlexandrianMonument.All.Select(monument => monument.Type)]), One(BuildingCatalog.FestivalSquare)],
            [One(BuildingCatalog.ScribalSchool), One(BuildingCatalog.Library)],
            [One(BuildingCatalog.Well), One(BuildingCatalog.WaterSupply), One(BuildingCatalog.Dentist), One(46), One(206), One(BuildingCatalog.Mortuary)],
            [One(BuildingCatalog.Firehouse), One(BuildingCatalog.Architect), One(BuildingCatalog.Police), One(BuildingCatalog.TaxCollector), One(BuildingCatalog.Courthouse), One(187), One(188), One(189), One(BuildingCatalog.FirstMansion), One(78), One(BuildingCatalog.LastMansion), One(BuildingCatalog.Roadblock), Menu(WaterCrossings, BuildingCatalog.LowBridge, BuildingCatalog.Ferry), Menu(Beautification, BuildingCatalog.Garden, BuildingCatalog.Plaza,
                BuildingCatalog.SmallStatue, BuildingCatalog.MediumStatue, BuildingCatalog.LargeStatue)],
            [Menu(Defenses, BuildingCatalog.Wall, BuildingCatalog.Tower, BuildingCatalog.Gatehouse), One(BuildingCatalog.Recruiter), Menu(Soldiers, Forts.Infantry, Forts.Archers, Forts.Charioteers), One(BuildingCatalog.Academy), One(BuildingCatalog.Weaponsmith), One(BuildingCatalog.ChariotMaker), One(BuildingCatalog.WarshipWharf), One(BuildingCatalog.TransportWharf)],
        ];

        /// <summary>The entries of a category that the city may build now.</summary>
        public static IReadOnlyList<MenuEntry> For(int category, Func<int, bool> isAllowed) =>
            Menus[category]
                .Select(entry => entry.Items.Count == 0 ? entry : entry with { Items = entry.Items.Where(isAllowed).ToArray() })
                .Where(entry => entry.Items.Count > 0 || BuildingCatalog.Find(entry.Type) != null && isAllowed(entry.Type))
                .ToArray();

        /// <summary>Every building of the menus, once.</summary>
        public static IEnumerable<int> All => Menus.SelectMany(menu => menu).SelectMany(entry => entry.Items.Count == 0 ? [entry.Type] : entry.Items).Distinct();

        /// <summary>The category that has the building, or -1.</summary>
        public static int CategoryOf(int type) => Array.FindIndex(Menus, menu => menu.Any(entry => entry.Type == type && entry.Items.Count == 0 || entry.Items.Contains(type)));

        /// <summary>Whether the category has anything to offer. Houses, roads and clearing always do.</summary>
        public static bool IsOpen(int category, Func<int, bool> isAllowed) =>
            category <= ClearLand || For(category, isAllowed).Count > 0;

        private static MenuEntry One(int type) => new(type, []);
        private static MenuEntry Menu(int name, params int[] items) => new(name, items);
    }
}
