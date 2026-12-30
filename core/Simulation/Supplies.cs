using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the player hears when they place a building that has nowhere to get what it needs from, as lines of the section of warnings.</summary>
    internal class Supplies(CityScene scene, Storage storage, Func<int, bool> canMake)
    {
        /// <summary>No more than these fit on the screen at once.</summary>
        private const int Most = 5;
        private const int FewWorkers = 10;
        private const int NeedsWorkers = 15, NoBazaar = 17, OpenRoute = 29, Order = 30, NoRecruiter = 40, NoWeapons = 41, NoTroops = 102;
        private const int NoJugglers = 42, NoMusicians = 43, NoDancers = 44, BuildJugglerSchool = 206, BuildConservatory = 207, BuildDanceSchool = 208;

        /// <summary>What to do to have a resource: build what makes it, import it, or first open a route to whoever sells it.</summary>
        private readonly record struct Remedy(int Resource, int Build, int Import = Order, int Open = OpenRoute);

        /// <summary>
        /// What to do to have something that is made of something else. The one who has the workshop hears about the raw material.
        /// </summary>
        private readonly record struct Craft(int Resource, int Raw, int Build, int BuildOrImport, int BuildOrOpen, int ImportRaw, int OpenRaw);

        private static readonly Remedy Clay = new(BuildingCatalog.MaterialOf(BuildingCatalog.Potter)!.Value, 34), ClayToImport = Clay with { Import = 145, Open = 144 };
        private static readonly Remedy Straw = new(BuildingCatalog.Straw, 81), StrawToImport = Straw with { Import = 147, Open = 146 };
        // The original changes the last two of each of these: it says to order what has no route, and to open the route that is open.
        private static readonly Remedy Oil = new(BuildingCatalog.Oil, 0), OilToImport = Oil with { Import = 258, Open = 257 };
        private static readonly Remedy Pottery = new(BuildingCatalog.ResourceOf(BuildingCatalog.Potter), 254), PotteryToImport = Pottery with { Import = 256, Open = 255 };

        /// <summary>The workshops that need a single thing, and the line that says it.</summary>
        private static readonly Dictionary<int, (int Needs, Remedy Remedy)> Workshops = new()
        {
            [BuildingCatalog.Brewery]         = (25, Of(BuildingCatalog.Brewery, 32)),
            [BuildingCatalog.Weaver]          = (26, Of(BuildingCatalog.Weaver, 33)),
            [BuildingCatalog.Potter]          = (27, Clay),
            [BuildingCatalog.Jeweler]         = (28, Of(BuildingCatalog.Jeweler, 35)),
            [BuildingCatalog.PapyrusMaker]    = (78, Of(BuildingCatalog.PapyrusMaker, 79)),
            [BuildingCatalog.CattleRanch]     = (80, Straw),
            [BuildingCatalog.CarpentersGuild] = (141, Of(BuildingCatalog.CarpentersGuild, 142)),
            [BuildingCatalog.PaintMaker]      = (259, Of(BuildingCatalog.PaintMaker, 260) with { Import = 261, Open = 262 }),
        };

        /// <summary>The services that use up what a workshop makes, and the line that says it.</summary>
        private static readonly Dictionary<int, (int Needs, Craft Craft)> Services = new()
        {
            [BuildingCatalog.SenetHouse]    = (135, Made(BuildingCatalog.Brewery, 136, 189, 190, 166, 167)),
            [BuildingCatalog.ScribalSchool] = (137, Made(BuildingCatalog.PapyrusMaker, 138, 191, 192, 168, 169)),
            [BuildingCatalog.Library]       = (137, Made(BuildingCatalog.PapyrusMaker, 138, 191, 192, 168, 169)),
            [BuildingCatalog.Mortuary]      = (139, Made(BuildingCatalog.Weaver, 140, 193, 194, 172, 173)),
            [BuildingCatalog.Zoo]           = (235, new(BuildingCatalog.GameMeat, BuildingCatalog.GameMeat, 236, 237, 238, Order, OpenRoute)),
        };

        private static readonly Craft PaintToMake = Made(BuildingCatalog.PaintMaker, 267, 266, 265, 261, 262);

        /// <summary>The materials of pyramids and mastabas: the line when it is the only one missing, and what to do when it is not.</summary>
        private static readonly Dictionary<int, (int Needs, Remedy Remedy)> Blocks = new()
        {
            [BuildingCatalog.Stone]     = (155, new(BuildingCatalog.Stone, 149, 151, 150)),
            [BuildingCatalog.Limestone] = (156, new(BuildingCatalog.Limestone, 152, 154, 153)),
            [BuildingCatalog.Bricks]    = (161, new(BuildingCatalog.Bricks, 158, 160, 159)),
        };

        private readonly SavedCity _city = scene.City;

        private static Remedy Of(int workshop, int build) => new(BuildingCatalog.MaterialOf(workshop)!.Value, build);
        private static Craft Made(int workshop, int build, int orImport, int orOpen, int importRaw, int openRaw) =>
            new(BuildingCatalog.ResourceOf(workshop), BuildingCatalog.MaterialOf(workshop)!.Value, build, orImport, orOpen, importRaw, openRaw);

        public IReadOnlyList<int> WarningsAbout(int type)
        {
            int first = FirstAbout(type);
            int troops = IsNoDefence(type) && Speech.IsUndefended(_city) ? NoTroops : 0;
            return [.. new[] { first, troops }.Where(line => line != 0).Concat(AboutSupplies(type)).Concat(AboutPerformers(type)).Take(Most)];
        }

        /// <summary>What whoever plans more houses should know first.</summary>
        public IReadOnlyList<int> WarningsAboutHouses()
        {
            const int tooFewJobs = 90, lowFood = 91, eatMore = 92, town = 300, manyIdle = 10;
            const int enough = 3; // the step of a city that makes nearly all that it eats
            const int noFood = 14, littleFood = 15; // lines of the overseer of the granaries
            var lines = new List<int>();
            if (_city.Population >= town)
            {
                var people = Population.Of(scene);
                if (!_city.Scenario.IsFedByCapital && Population.StepOf(people.Fed * 100 / _city.Population) < enough) lines.Add(eatMore);
                if (_city.File.Mission != 0 && _city.Workforce.Unemployment > manyIdle) lines.Add(tooFewJobs);
                if (people.Stock is noFood or littleFood) lines.Add(lowFood);
            }
            if (Immigration.WhyNot(_city, _city.People[PeopleFact.Flow], onlyProblems: true) is { } why) lines.Add(why);
            return lines;
        }

        /// <summary>The city could do without it while an army comes.</summary>
        private static bool IsNoDefence(int type) => BuildingCatalog.GodOf(type) != null || BuildingCatalog.IsMansion(type) || BuildingCatalog.IsPalace(type)
            || type is BuildingCatalog.Bandstand or BuildingCatalog.Booth or BuildingCatalog.SenetHouse or BuildingCatalog.Pavilion or BuildingCatalog.Conservatory or BuildingCatalog.DanceSchool
                or BuildingCatalog.JugglerSchool or BuildingCatalog.Police or BuildingCatalog.Architect or BuildingCatalog.TaxCollector or BuildingCatalog.Roadblock or BuildingCatalog.Firehouse
                or BuildingCatalog.Courthouse or BuildingCatalog.Zoo;

        /// <summary>Only one of these at a time, or zero.</summary>
        private int FirstAbout(int type) =>
            scene.Models[type].Employees > 0 && _city.Workforce.Missing >= FewWorkers ? NeedsWorkers
            : type switch
            {
                BuildingCatalog.Granary   when !Works(BuildingCatalog.Bazaar)        => NoBazaar,
                BuildingCatalog.Booth     when !Works(BuildingCatalog.JugglerSchool) => NoJugglers,
                BuildingCatalog.Bandstand when !Works(BuildingCatalog.Conservatory)  => NoMusicians,
                BuildingCatalog.Pavilion  when !Works(BuildingCatalog.DanceSchool)   => NoDancers,
                Forts.Charioteers or Forts.Archers or Forts.Infantry when !Works(BuildingCatalog.Recruiter) => NoRecruiter,
                BuildingCatalog.Recruiter when storage.StockOf(BuildingCatalog.Weapons) == 0 => NoWeapons,
                _ => 0,
            };

        private IEnumerable<int> AboutPerformers(int type)
        {
            if (type is not (BuildingCatalog.Booth or BuildingCatalog.Bandstand or BuildingCatalog.Pavilion)) yield break;
            if (!Has(BuildingCatalog.JugglerSchool)) yield return BuildJugglerSchool;
            if (type != BuildingCatalog.Booth && !Has(BuildingCatalog.Conservatory)) yield return BuildConservatory;
            if (type == BuildingCatalog.Pavilion && !Has(BuildingCatalog.DanceSchool)) yield return BuildDanceSchool;
        }

        private IEnumerable<int> AboutSupplies(int type)
        {
            if (Services.TryGetValue(type, out var service))
                return [.. storage.StockOf(service.Craft.Resource) > 0 ? [] : About(service.Needs, service.Craft), .. type == BuildingCatalog.Zoo ? About(80, StrawToImport) : []];
            if (MonumentPlan.OfType(type) is { } plan) return AboutBlocks(plan.Materials);
            // Whoever has some of the product already is not told anything.
            if (type != BuildingCatalog.ArtisansGuild && BuildingCatalog.ResourceOf(type) is > 0 and var product && storage.StockOf(product) > 0) return [];
            if (Workshops.TryGetValue(type, out var workshop)) return About(workshop.Needs, workshop.Remedy);
            return type switch
            {
                BuildingCatalog.Brickworks    => AboutTwo(143, (27, Clay), ClayToImport, (80, Straw), StrawToImport),
                BuildingCatalog.LampMaker     => AboutTwo(253, (263, Oil), OilToImport, (264, Pottery), PotteryToImport),
                BuildingCatalog.ArtisansGuild => AboutArtisans(),
                BuildingCatalog.Pharos        => AboutImported(BuildingCatalog.Marble, 240),
                BuildingCatalog.GreatLibrary  => [.. AboutImported(BuildingCatalog.Marble, 240), .. AboutImported(BuildingCatalog.Copper, 239)],
                BuildingCatalog.Caesareum     => [.. AboutImported(BuildingCatalog.Marble, 240), .. AboutImported(BuildingCatalog.Granite, 246)],
                _ => [],
            };
        }

        private IEnumerable<int> About(int needs, Remedy remedy) => IsMissing(remedy.Resource) ? [needs, .. ToHave(remedy)] : [];

        /// <summary>One line for both, or one about the only one that is missing.</summary>
        private IEnumerable<int> AboutTwo(int needs, (int Needs, Remedy Remedy) one, Remedy oneOfBoth, (int Needs, Remedy Remedy) other, Remedy otherOfBoth) =>
            IsMissing(one.Remedy.Resource) && IsMissing(other.Remedy.Resource) ? [needs, .. ToHave(oneOfBoth), .. ToHave(otherOfBoth)]
            : [.. About(one.Needs, one.Remedy), .. About(other.Needs, other.Remedy)];

        private IEnumerable<int> AboutBlocks(IReadOnlyList<int> materials)
        {
            const int stoneAndLimestone = 148, bricksAndLimestone = 157;
            var (first, last) = (Blocks[materials[0]], Blocks[materials[^1]]);
            var (one, other)  = (first.Remedy with { Import = Order, Open = OpenRoute }, last.Remedy with { Import = Order, Open = OpenRoute });
            return materials.Count == 1 ? About(first.Needs, one)
                : AboutTwo(materials[0] == BuildingCatalog.Bricks ? bricksAndLimestone : stoneAndLimestone, (first.Needs, one), first.Remedy, (last.Needs, other), last.Remedy);
        }

        private IEnumerable<int> AboutArtisans()
        {
            const int needsBoth = 268;
            bool hasClay = !IsMissing(Clay.Resource), hasPaint = !IsMissing(PaintToMake.Resource);
            return hasClay && hasPaint ? [] : [needsBoth, .. hasClay ? [] : ToHave(ClayToImport), .. hasPaint ? [] : ToHave(PaintToMake)];
        }

        private IEnumerable<int> AboutImported(int resource, int needs) => IsMissing(resource) ? [needs, .. ToImport(resource, Order, OpenRoute)] : [];

        private IEnumerable<int> About(int needs, Craft craft) => [needs, .. Makers(craft.Raw).Any(Has) ? [] : ToHave(craft)];

        private IEnumerable<int> ToHave(Remedy remedy) =>
            remedy.Build != 0 && canMake(remedy.Resource == BuildingCatalog.Straw ? BuildingCatalog.ResourceOf(BuildingCatalog.GrainFarm) : remedy.Resource)
                ? [remedy.Build] : ToImport(remedy.Resource, remedy.Import, remedy.Open);

        private IEnumerable<int> ToHave(Craft craft)
        {
            bool isRawSold = _city.Commerce.CanBuy(craft.Raw), isSold = _city.Commerce.CanBuy(craft.Resource), hasWorkshop = Makers(craft.Resource).Any(Has);
            return !hasWorkshop && (isRawSold || canMake(craft.Raw)) ? isSold ? ToImport(craft.Resource, craft.BuildOrImport, craft.BuildOrOpen) : [craft.Build]
                : hasWorkshop && isRawSold ? ToImport(craft.Raw, craft.ImportRaw, craft.OpenRaw)
                : isSold ? ToImport(craft.Resource, Order, OpenRoute) : [];
        }

        private IEnumerable<int> ToImport(int resource, int import, int open) =>
            !_city.Commerce.CanBuy(resource, isOpen: true) ? [open]
            : _city.Commerce.OrderOf(resource) is TradeOrder.Import or TradeOrder.ImportAsNeeded ? [] : [import];

        /// <summary>Nobody at work makes it, and there is none in the yards.</summary>
        private bool IsMissing(int resource) => storage.StockOf(resource) == 0 && !Makers(resource).Any(Works);

        private static IEnumerable<int> Makers(int resource) => BuildingCatalog.All.Select(kind => kind.Type).Where(type => BuildingCatalog.Makes(type, resource));

        private bool Has(int type)   => _city.Buildings().Any(b => b.Type == type);
        private bool Works(int type) => _city.Buildings().Any(b => b.Type == type && b.Workers > 0);
    }
}
