using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the overseers and the panels tell about the city. All of it is counted when asked.</summary>
    public sealed class CityRecords
    {
        private readonly CityScene _scene;
        private readonly SavedCity _city;
        private readonly Storage _storage;
        private readonly Trade _trade;
        private readonly Finance _finance;
        private readonly Ratings _ratings;
        private readonly Flood _flood;
        private readonly Events _events;
        private readonly Monuments _monuments;
        private readonly Army _army;
        private readonly Navy _navy;

        internal CityRecords(CityScene scene, Storage storage, Trade trade, Finance finance, Ratings ratings, Flood flood, Events events, Monuments monuments, Army army, Navy navy)
        {
            (_scene, _city) = (scene, scene.City);
            (_storage, _trade, _finance, _ratings, _flood, _events, _monuments, _army, _navy) = (storage, trade, finance, ratings, flood, events, monuments, army, navy);
        }

        /// <summary>What the people eat, how many places they have and whether they come or leave.</summary>
        public PopulationStanding Population => Simulation.Population.Of(_scene);
        /// <summary>How many people live in the houses of each level.</summary>
        public IReadOnlyList<int> PeopleByLevel => Simulation.Population.ByLevel(_city);
        /// <summary>The houses of each level that the city has.</summary>
        public IReadOnlyList<HousesOfLevel> Houses => HousesOfLevel.Of(_city);

        /// <summary>What the chief overseer says about each matter, and the line with the time of the next flood.</summary>
        public (IReadOnlyList<Matter> Matters, GameTextLine? Flood) Review => (Chief.Review(_city, Population, Threat, _city.Events.All.ToArray(), _flood), Chief.DateOf(_flood));

        public HealthStanding PublicHealth => PublicServices.Health(_city, _scene.Models, _ratings);
        /// <summary>The schools and the libraries, and the line of the section of texts about learning with the advice.</summary>
        public (IReadOnlyList<ServiceStanding> Services, int Advice) Learning => PublicServices.Learning(_city, _scene.Models, _ratings);
        /// <summary>Jugglers, musicians, dancers, senet players and zoos, and the line of the section of texts about diversions with the advice.</summary>
        public (IReadOnlyList<ServiceStanding> Services, int Advice) Diversions => PublicServices.Diversions(_city, _scene.Models);

        /// <summary>The temples of each god and what it feels, in the order of the gods.</summary>
        public IReadOnlyList<GodStanding> Worship => Simulation.Worship.Of(_city);
        /// <summary>Line of the section of texts about temples with what the priests advise.</summary>
        public int WorshipAdvice => Simulation.Worship.Advice(_city, _scene.Models);

        /// <summary>What the taxes of the whole year should come to.</summary>
        public int ExpectedTaxes => _finance.ExpectedTaxes();

        /// <summary>What the wages of the whole year should come to.</summary>
        public int ExpectedPayroll => _finance.ExpectedPayroll;

        /// <summary>What the people compare the wages to, which is what the kingdom pays unless a god helps.</summary>
        public int ExpectedWages => TempleComplexes.ExpectedWages(_city);

        /// <summary>As far as prosperity can go with the houses of now.</summary>
        public int HighestProsperity => _ratings.HighestProsperity();
        /// <summary>Lines of the section of texts about ratings that explain one of them.</summary>
        public IReadOnlyList<int> AdviceOn(Rating rating) => _ratings.AdviceOn(rating);

        /// <summary>The resources that the city may make or trade.</summary>
        public IReadOnlyList<int> Goods => Enumerable.Range(1, Commerce.Resources - 1).Where(resource => resource != Building.Gold
            && (_city.Commerce.CanBuy(resource) || _city.Commerce.CanSell(resource) || CanMake(resource))).ToArray();

        /// <summary>The mission lets the city make it, now or after a lesson.</summary>
        public bool CanMake(int resource) =>
            BuildingCatalog.All.Any(kind => BuildingCatalog.Makes(kind.Type, resource) && _city.Permissions.WillAllow(kind.Type)) && (resource != BuildingCatalog.Straw || _city.Permissions.UsesStraw);

        /// <summary>What the storage yards have of it.</summary>
        public int StockOf(int resource) => _storage.StockOf(resource);

        /// <summary>Loads of it that the overseer of commerce finds enough.</summary>
        public int EnoughOf(int resource) => _trade.EnoughOf(resource);

        /// <summary>Buildings that make it: how many have workers, and how many do not.</summary>
        public (int Working, int Idle) IndustriesOf(int resource)
        {
            var makers  = _city.Buildings().Where(b => !b.IsHouse && BuildingCatalog.ResourceOf(b.Type) == resource).ToArray();
            int working = makers.Count(b => b.Workers > 0);
            return (working, makers.Length - working);
        }

        /// <summary>What Pharaoh and other cities ask for and still wait for.</summary>
        public IReadOnlyList<ScenarioEvent> Requests => _events.Requests.ToArray();

        public int StockFor(ScenarioEvent request) => _events.StockFor(request);
        public bool CanAnswer(ScenarioEvent request) => _events.CanAnswer(request);

        /// <summary>The monuments that the scenario asks for.</summary>
        public IReadOnlyList<MonumentStanding> MonumentsAsked => _monuments.Standing();

        /// <summary>The most loads of a burial provision that can be sent now.</summary>
        public int MostToBury(int resource) => Math.Min(_city.Provisions.Missing(resource), _storage.StockFor(StoreUsers.Tombs, resource) / Carts.Load);

        /// <summary>The companies of the city, for the military overseer.</summary>
        public IReadOnlyList<CompanyOrders> Companies => _city.OwnCompanies().Select(company => new CompanyOrders(_city, _army, company.Id)).ToArray();

        /// <summary>The battles far away that need troops of the city, or have them.</summary>
        public IReadOnlyList<ScenarioEvent> Battles => _events.Battles.ToArray();
        /// <summary>A battle that needs troops of the city, and still waits for them, is by sea or by land.</summary>
        public bool AreTroopsNeeded(bool isBySea) => _events.Battles.Any(each => each.Troops == TroopState.Waiting && _events.IsBySea(each) == isBySea);
        public bool IsBySea(ScenarioEvent battle) => _events.IsBySea(battle);
        /// <summary>Months in which troops may still leave and arrive in time.</summary>
        public int MonthsToLeave(ScenarioEvent battle) => _events.MonthsToLeave(battle);
        /// <summary>The warships of the city, for the military overseer.</summary>
        public IReadOnlyList<ShipOrders> Warships => ShipsOf(Navy.Warship);
        public int TransportCount => ShipsOf(Navy.Transport).Length;
        private ShipOrders[] ShipsOf(int type) =>
            _city.Figures().Where(ship => ship.Type == type && ship.Action != Navy.Sinking).Select(ship => new ShipOrders(_city, _navy, _army, ship)).ToArray();
        public Threat Threat => _events.Threat;

        /// <summary>What there is to know about a cell.</summary>
        public Report ReportOn(int x, int y) => Reports.About(_scene, x, y, Goods);
    }
}
