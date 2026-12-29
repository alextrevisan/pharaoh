using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    public enum Disaster { Fire, Collapse, Disease, Plague, Malaria }

    /// <summary>
    /// What happens in the city as time passes. Each part has its step of the day, measured in saved games of the
    /// original.
    /// </summary>
    public class CityLife
    {
        // The step to merge houses is only known to be between 36 and 20 of the next day.
        private const int GodsStep = 1, DebtStep = 4, ForgetStep = 12, TradeStep = 32, RoadStep = 21, HouseStep = 23, WorkStep = 25, WaterStep = 28, SendStep = 31, FirstCommandStep = 5, SecondCommandStep = 29,
            FirstDayOfGoods = 0, SecondDayOfGoods = 7, DecayStep = 35, DesirabilityStep = 37, EvolutionStep = 40, MergeStep = 43, RiskStep = 44, MoneyStep = 34, CrimeStep = 45;

        private readonly SavedCity _city;
        private readonly CityMap _map;
        private readonly CityScene _scene;
        private readonly HouseGrowth _growth;
        private readonly Immigration _immigration;
        private readonly Labor _labor;
        private readonly Services _services;
        private readonly Walking _walking;
        private readonly Desirability _desirability;
        private readonly Surroundings _surroundings;
        private readonly Evolution _evolution;
        private readonly Hunting _hunting;
        private readonly Beasts _beasts;
        private readonly Herds _herds;
        private readonly Shoals _shoals;
        private readonly Gathering _reeds, _wood;
        private readonly Food _food;
        private readonly Fires _fires;
        private readonly Mining _mining;
        private readonly Entertainment _entertainment;
        private readonly Storage _storage;
        private readonly Industry _industry;
        private readonly Flood _flood;
        private readonly Farming _farming;
        private readonly Irrigation _irrigation;
        private readonly Monuments _monuments;
        private readonly WorksByKind _works;
        private readonly Sleds _sleds;
        private readonly TempleComplexes _complexes;
        private readonly Finance _finance;
        private readonly Caravans _caravans;
        private readonly Trade _trade;
        private readonly Ships _ships;
        private readonly Fishing _fishing;
        private readonly Shipwrights _shipwrights;
        private readonly Navy _navy;
        private readonly Docks _docks;
        private readonly Celebrants _celebrants;
        private readonly Ferries _ferries;
        private readonly Ratings _ratings;
        private readonly Events _events;
        private readonly Gods _gods;
        private readonly Health _health;
        private readonly Efficiency _efficiency;
        private readonly Mood _mood;
        private readonly Crime _crime;
        private readonly TombRobbers _robbers;
        private readonly Army _army;
        private readonly Combat _combat;
        private readonly Earthquakes _quakes;
        private readonly Invasions _invasions;
        private readonly Sentries _sentries;
        private readonly Fleets _fleets;
        private readonly FigureMovers _movers;
        private readonly DayPlan _day;
        private int _monthsWithoutComplaint;

        private static readonly int[] Milestones = [500, 1000, 2000, 3000, 5000, 10000, 15000, 20000, 25000];
        private const int FirstMilestone = 101, EmployeesNeeded = 136, CityLost = 311, MonthsBetweenComplaints = 6; // the first two are messages

        /// <summary>What the screen draws of the city.</summary>
        public CityView View { get; }

        /// <summary>What the gods feel and do.</summary>
        internal Gods Gods => _gods;
        internal Health Health => _health;
        internal Mood Mood => _mood;
        internal Crime Crime => _crime;
        public Festivals Festivals { get; }
        internal FigureMovers Movers => _movers;
        internal DayPlan Day => _day;

        /// <summary>What the people eat, how many places they have and whether they come or leave.</summary>
        public PopulationStanding Population => Simulation.Population.Of(_scene);
        /// <summary>How many people live in the houses of each level.</summary>
        /// <summary>What the people compare the wages to, which is what the kingdom pays unless a god helps.</summary>
        public int ExpectedWages => TempleComplexes.ExpectedWages(_city);

        public IReadOnlyList<int> PeopleByLevel => Simulation.Population.ByLevel(_city);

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

        /// <summary>The city has a building of this type.</summary>
        public bool HasPalaceAt(int x, int y) => _map.Contains(x, y) && _city.BuildingAt(x, y) is > 0 and var id && BuildingCatalog.IsPalace(_city.Building(id).Type);

        public bool HasBuilding(int type) => _city.Buildings().Any(b => b.Type == type || BuildingCatalog.IsMansion(type) && BuildingCatalog.IsMansion(b.Type)
            || BuildingCatalog.IsPalace(type) && BuildingCatalog.IsPalace(b.Type) || TempleComplex.Has(type) && TempleComplex.Has(b.Type));
        /// <summary>The god of the temple complex, or null if there is none.</summary>
        public int? GodOfComplex => _complexes.Whole is { } complex ? BuildingCatalog.GodOf(complex.Type) : null;

        /// <summary>The god whose statues the gatehouses have, from 0: the patron or, if there is none, the first that people know.</summary>
        public int Patron => Enumerable.Range(0, BuildingCatalog.Gods).OrderByDescending(god => _city.Permissions.RoleOf(god)).First();

        public bool HasAllForts => _army.HasAllForts;
        /// <summary>A choice of the player: the gods that are fond of the city may help to build its pyramids and mastabas.</summary>
        public bool GodsMayBuild { get; set; }

        /// <summary>A choice of the player, which the original does not have. See <see cref="Walking.ForcesWalkers"/>.</summary>
        public bool ForcesWalkers { get => _walking.ForcesWalkers; set => _walking.ForcesWalkers = value; }
        /// <summary>Another one: new granaries and storage yards take nothing until the player says what.</summary>
        public bool StoresStartClosed { get; set; }
        /// <summary>Storage yards and granaries only serve those whom the player lets in.</summary>
        public bool StoresChooseUsers { get => _scene.StoresChooseUsers; set => _scene.StoresChooseUsers = value; }

        /// <summary>It is told on the same day that there is enough to answer a request, and not only when the month turns.</summary>
        public bool TellsReadyAtOnce { get; set; }

        /// <summary>The same. See <see cref="Labor.IsShared"/>.</summary>
        public bool SharesLabor { get => _labor.IsShared; set => _labor.IsShared = value; }

        public bool HasAllDocks => _city.Buildings().Count(b => b.Type == BuildingCatalog.Dock) >= Shore.MostDocks;
        public bool HasAllWarshipWharves => _city.Buildings().Count(b => b.Type == BuildingCatalog.WarshipWharf) >= Shore.MostWarshipWharves;

        /// <summary>
        /// The table of reasons tells how the news of the events explain each other, and the one of taxes what people think of them.
        /// </summary>
        public CityLife(SavedCity city, BuildingModels models, int? seed = null, EventReasons? reasons = null, TaxTolerance? taxes = null, FigureModels? figures = null)
        {
            _city  = city;
            _map   = city.Map;
            _scene = new CityScene(city, models, seed is { } fixedSeed ? new Random(fixedSeed) : new Random());
            var walking  = new Walking(_scene);
            _walking     = walking;
            _growth      = new HouseGrowth(_scene);
            _immigration = new Immigration(_scene, walking, _growth);
            _immigration.Warned += line => Warned?.Invoke(line);
            _mood        = new Mood(_scene, taxes ?? TaxTolerance.None);
            _mood.Warned += line => Warned?.Invoke(line);
            _crime       = new Crime(_scene, walking);
            _crime.Warned += line => Warned?.Invoke(line);
            _combat      = new Combat(_scene, walking, figures ?? FigureModels.Default);
            _army        = new Army(_scene, walking, _combat);
            _army.Warned += line => Warned?.Invoke(line);
            _sentries    = new Sentries(_scene, walking, _combat);
            _army.Guard  = _sentries.Send;
            _labor       = new Labor(_scene, walking);
            _fires       = new Fires(_scene, walking);
            _invasions   = new Invasions(_scene, walking, _combat, _fires);
            _invasions.Razing += _crime.Plunder;
            _fleets      = new Fleets(_scene, walking, _combat, _invasions);
            _services    = new Services(_scene, walking, _fires);
            _desirability = new Desirability(_scene);
            _desirability.Measure(); // a save tells it only for the buildings
            _surroundings = new Surroundings(_scene);
            _evolution   = new Evolution(_scene, _growth);
            city.CountTeams();
            city.ForgetLostTraders();
            city.MendCells();
            city.Commerce.MendGoods();
            _herds       = new Herds(_scene, walking);
            _hunting     = new Hunting(_scene, walking, _herds);
            _beasts      = new Beasts(_scene, walking, _combat, _herds);
            _efficiency  = new Efficiency(_scene);
            _reeds       = new Gathering(_scene, walking, Crop.Reeds);
            _wood        = new Gathering(_scene, walking, Crop.Trees);
            _storage     = new Storage(_scene);
            _industry    = new Industry(_scene, walking, _storage);
            _food        = new Food(_scene, walking, _storage, _industry);
            _flood       = new Flood(_scene);
            _flood.Reopen();
            _industry.IsCutOff = building => BuildingCatalog.IsFarm(building.Type) && _scene.IsOnFloodplain(building) && _flood.KeepsPeopleAway;
            _sleds       = new Sleds(_scene, walking, _storage);
            _works       = new WorksByKind(new PyramidWorks(_scene, walking, _sleds), new Obelisks(_scene, walking, _storage), new SunTemples(_scene, walking, _storage, _sleds),
                new Mausoleums(_scene, walking, _storage, _sleds), new RoyalTombs(_scene, walking, _sleds), new AbuSimbelWorks(_scene, walking, _sleds), new AlexandrianWorks(_scene, walking, _sleds), new Sphinxes(_scene, walking));
            _complexes   = new TempleComplexes(_scene);
            _monuments   = new Monuments(_scene, walking, _sleds, _works.Pyramids,
                [_works.Obelisks, _works.SunTemples, _works.Mausoleums, _works.Tombs, _works.AbuSimbel, _works.Alexandria, _works.Sphinxes]);
            _robbers     = new TombRobbers(_scene, walking, _works.Pyramids, _works.Tombs);
            _robbers.Warned += line => Warned?.Invoke(line);
            _crime.Robbers     = _robbers;
            _combat.Vanishing += _robbers.Bury;
            _farming     = new Farming(_scene, walking, _flood, _industry, _monuments);
            _irrigation  = new Irrigation(_scene, _flood, _farming);
            _flood.HarvestTime += _farming.Harvest;
            _flood.HarvestNears += _farming.LookForRoom;
            _farming.Warned += line => Warned?.Invoke(line);
            _flood.Foretold += message => Announced?.Invoke(message);
            _finance     = new Finance(_scene);
            _finance.Announced += message => Announced?.Invoke(message);
            _trade       = new Trade(_scene, _storage);
            _caravans    = new Caravans(_scene, walking, _storage, _trade);
            _ships       = new Ships(_scene, walking, _trade);
            _ships.Announced += message => Announced?.Invoke(message);
            _fishing     = new Fishing(_scene, walking, _industry);
            _shipwrights = new Shipwrights(_scene, walking, _combat);
            _navy        = new Navy(_scene, walking, _combat, _shipwrights, _army);
            _army.Unload = _navy.Land;
            _docks       = new Docks(_scene, walking, _storage, _trade);
            _ferries     = new Ferries(_scene, walking);
            walking.Ferries = _ferries;
            _ferries.Update();
            _ratings     = new Ratings(_scene, _finance);
            _events      = new Events(_scene, _storage, _ratings, _fires, _flood, _crime, _invasions, _fleets, _army, _navy, reasons);
            _fleets.Landed += _events.Disembark;
            _quakes      = new Earthquakes(_scene, _fires) { IsOfMonument = (x, y) => MonumentAt(x, y) != null };
            _quakes.Began  += _events.TellQuake;
            _quakes.Opened += place => Sounded?.Invoke(new CitySound(CitySounds.Collapse, place.X, place.Y));
            _events.Announced += message => Announced?.Invoke(message);
            _events.AnnouncedAt += (message, place) => AnnouncedAt?.Invoke(message, place);
            Festivals    = new Festivals(city, _storage);
            Festivals.Held += message => Announced?.Invoke(message);
            _celebrants  = new Celebrants(_scene, walking);
            Festivals.Celebrated += _celebrants.Gather;
            _health      = new Health(_scene, walking);
            _health.Struck += (disaster, type, place) => Struck?.Invoke(disaster, type, place);
            _health.Killed += () => Teach(Lesson.Health);
            _health.Warned += line => Warned?.Invoke(line);
            _gods        = new Gods(_scene, _storage, _ratings, _fires, _flood, _farming, Festivals, _health, _immigration);
            _gods.Acted  += message => Announced?.Invoke(message);
            _gods.HelpsToBuild = HelpToBuild;
            _events.Told  += news => Told?.Invoke(news);
            _events.Ready += request => RequestReady?.Invoke(request);
            foreach (var works in _monuments.Works)
            {
                if (works is not PyramidWorks) works.Finished += _ => _monuments.Rate(); // the pyramids are rated with each block
                works.Finished += Congratulate;
            }
            void Congratulate(string monument) => Told?.Invoke(new EventNews($"{monument}_congratulations_title", $"{monument}_congratulations", string.Empty, default, default, 0, GiftAnswer.None));
            _herds.Gather();
            _hunting.ShowAnimals();
            _beasts.Show();
            _shoals      = new Shoals(_scene);
            _shoals.Show();
            _mining      = new Mining(_scene, walking);
            _entertainment = new Entertainment(_scene, walking);
            _entertainment.Locate();
            _mining.Delivered += () =>
            {
                if (_city.GoldMined < Permissions.GoldToWorship) return;
                Teach(Lesson.Gods);
            };
            _combat.Heard += (figure, cry) => Hear(CitySounds.Of(figure.Type, cry, System.Random.Shared.Next), figure);
            _hunting.Shot += hunter => Hear(CitySounds.ShotAt(Hunting.QuarryOf(_city)), hunter);
            _hunting.Hit  += prey => Hear(CitySounds.Of(prey.Type, Cry.Death, System.Random.Shared.Next), prey);
            _fires.Ignited   += (_, place) => Sounded?.Invoke(new CitySound(CitySounds.Fire, place.X, place.Y));
            _fires.Collapsed += (_, place) => Sounded?.Invoke(new CitySound(CitySounds.Collapse, place.X, place.Y));
            _fires.Ignited   += (type, place) => Tell(Disaster.Fire, Lesson.Fire, type, place);
            _fires.Collapsed += (type, place) => Tell(Disaster.Collapse, Lesson.Collapse, type, place);
            _industry.Supplied += type =>
            {
                if (type == BuildingCatalog.ScribalSchool) Teach(Lesson.Trade);
            };
            _industry.Stored += (resource, stock) =>
            {
                if (resource <= Building.FoodKinds && stock >= Permissions.FoodToDrink) Teach(resource == BuildingCatalog.GameMeat ? Lesson.Water : Lesson.Industry);
                if (resource == Building.Pottery && stock >= Permissions.PotteryToBeautify) Teach(Lesson.Beautification);
            };
            _movers = MoversOfFigures();
            _day    = PlanOfTheDay();
            View    = new CityView(_scene, new Overlays(_scene, _efficiency), _works, _army, _farming, _flood, walking);
        }

        // In this order: of the rules that serve a figure, the first one wins.
        private FigureMovers MoversOfFigures()
        {
            var movers = new FigureMovers();
            movers.On(Fleets.Has, "Fleets.Move", _fleets.Move);
            movers.On(Navy.Has, "Navy.Move", _navy.Move);
            movers.On(type => !Hunting.IsAnimal(type) && type is not (Fishing.Boat or Ships.Ship), "Combat.Continue", _combat.Continue, when: Combat.IsFighting);
            movers.On(Fighters.IsMissile, "Combat.Fly", _combat.Fly);
            movers.On(Fighters.IsEnemy, "Invasions.Move", _invasions.Move);
            movers.On(type => type == Crime.Thief, "Crime.Move", _crime.Move);
            movers.On(type => type == TombRobbers.Robber, "TombRobbers.Move", _robbers.Move);
            movers.On(type => type == Army.Standard, "Army.Wave", _army.Wave);
            movers.On(Army.IsSoldier, "Army.Move", _army.Move);
            movers.On(type => type == Sentries.Sentry, "Sentries.Move", _sentries.Move);
            movers.On(type => type == Hunting.Hunter, "Hunting.Move", _hunting.Move);
            movers.On(type => type == Hunting.Spear, "Hunting.MoveSpear", _hunting.MoveSpear);
            movers.On(type => type == Crop.Reeds.Gatherer, "Reeds.Move", _reeds.Move);
            movers.On(type => type == Crop.Trees.Gatherer, "Wood.Move", _wood.Move);
            movers.On(type => type == Carts.Man, "Mining.Move", _mining.Move, when: man => Mining.Has(_city.Building(man.Building)));
            movers.On(type => type == Industry.YardMan, "Industry.MoveYardMan", _industry.MoveYardMan);
            movers.On(type => type == Carts.Man, "Industry.Move", _industry.Move, when: man => Industry.Has(_city.Building(man.Building)));
            movers.On(type => type == Farming.Peasant, "Farming.Move", _farming.Move);
            movers.On(type => type is Monuments.Bricklayer or Monuments.Stonemason, "Monuments.MoveLayer", _monuments.MoveLayer);
            movers.On(type => type == Monuments.Carpenter, "Monuments.MoveCarpenter", _monuments.MoveCarpenter);
            movers.On(type => type == RoyalTombs.Artisan, "RoyalTombs.MoveArtisan", _works.Tombs.MoveArtisan);
            movers.On(type => type is Monuments.Puller or Monuments.Sled, "Sleds.Follow", _sleds.Follow);
            movers.On(type => type == Food.Trader, "Food.MoveTrader", _food.MoveTrader);
            movers.On(type => type == Caravans.Leader, "Caravans.Move", _caravans.Move);
            movers.On(type => type == Caravans.Donkey, "Caravans.Follow", _caravans.Follow);
            movers.On(type => type == Ships.Ship, "Ships.Move", _ships.Move);
            movers.On(type => type == Fishing.Boat, "Fishing.Move", _fishing.Move);
            movers.On(type => type == Docks.Docker, "Docks.Move", _docks.Move);
            movers.On(type => type == Ferries.Boat, "Ferries.Move", _ferries.Move);
            movers.On(type => type == Food.Buyer, "Food.MoveBuyer", _food.MoveBuyer);
            movers.On(type => type == Food.Boy, "Food.MoveBoy", _food.MoveBoy);
            movers.On(Hunting.IsAnimal, "Hunting.MoveAnimal", _hunting.MoveAnimal);
            movers.On(Beasts.Has, "Beasts.Move", _beasts.Move);
            movers.On(type => type == Shoals.Shoal, "Shoals.Move", _shoals.Move);
            movers.On(type => type == Figure.Immigrant, "Immigration.Move", _immigration.Move);
            movers.On(type => type == Figure.Emigrant, "Immigration.MoveAway", _immigration.MoveAway);
            movers.On(type => type == Figure.Homeless, "Immigration.MoveHomeless", _immigration.MoveHomeless);
            movers.On(type => type == Figure.Recruiter, "Labor.MoveRecruiter", _labor.MoveRecruiter);
            movers.On(type => type == Celebrants.Celebrant, "Celebrants.Move", _celebrants.Move);
            movers.On(type => type == Health.Plagued, "Health.Move", _health.Move);
            movers.On(Entertainment.IsPerformer, "Entertainment.Move", _entertainment.Move, when: Entertainment.IsGoing);
            movers.On(Services.Has, "Services.Move", _services.Move);
            return movers;
        }

        // Within a step, the works are done in the order given here.
        private DayPlan PlanOfTheDay()
        {
            var day = new DayPlan();
            day.At(GodsStep, "gods", _gods.Update);
            day.At(GodsStep, "mood", () =>
            {
                if (_city.CurrentDay is Mood.FirstDay or Mood.SecondDay) _mood.Update();
            });
            day.At(GodsStep, "crime", _crime.Grow);
            day.At(GodsStep, "entertainment lesson", () =>
            {
                if (_city.Permissions.WasGiven(Lesson.Gods) && _city.DivineOf(Divine.Mood, Gods.Bast) >= Gods.BastToEntertain) Teach(Lesson.Entertainment);
            });
            day.At(DebtStep, "debt", _finance.HelpInDebt);
            day.At(FirstCommandStep, "give up", _combat.GiveUp);
            foreach (int step in (int[])[FirstCommandStep, SecondCommandStep])
            {
                day.At(step, "command", _army.Command);
                day.At(step, "invasions", _invasions.Update);
            }
            day.At(ForgetStep, "forget houses", _labor.ForgetHouses);
            day.At(RoadStep, "roads", FindRoads);
            day.At(RoadStep, "river", _docks.FindRiver);
            day.At(HouseStep, "houses", _immigration.UpdateHouses);
            day.At(WorkStep, "workers", ShareWorkers);
            day.At(WorkStep, "ferries", _ferries.Update);
            day.At(WaterStep, "wells", _services.ReachWells);
            day.At(WaterStep, "irrigation", _irrigation.Flow);
            day.At(SendStep, "mines", _mining.Work);
            day.At(SendStep, "industry", _industry.Work);
            day.At(SendStep, "wharves", _fishing.Work);
            day.At(SendStep, "efficiency", _efficiency.Measure);
            day.At(SendStep, "shipwrights", _shipwrights.Work);
            day.At(SendStep, "ferries", _ferries.Work);
            day.At(SendStep, "farms", _farming.Grow);
            day.At(SendStep, "reeds", _reeds.Grow);
            day.At(SendStep, "trees", _wood.Grow);
            day.At(SendStep, "army", _army.Update);
            day.At(SendStep, "walkers", SendWalkers);
            day.At(MoneyStep, "money", _crime.ShareMoney);
            day.At(DecayStep, "decay", _services.Decay);
            day.At(DecayStep, "entertainment", _entertainment.Update);
            day.At(DesirabilityStep, "desirability", _desirability.Update);
            day.At(EvolutionStep, "evolution", _evolution.Update);
            day.At(EvolutionStep, "goods", () =>
            {
                if (_city.CurrentDay is FirstDayOfGoods or SecondDayOfGoods) _food.UseGoods(_city.CurrentDay == FirstDayOfGoods);
            });
            day.At(EvolutionStep, "education lesson", () =>
            {
                if (_city.Permissions.WillGive(Lesson.Education) && _city.Buildings().Any(b => b.Type == Permissions.HouseToTeach)) Teach(Lesson.Education);
            });
            day.At(EvolutionStep, "monuments lesson", () =>
            {
                if (_city.Permissions.WillGive(Lesson.Monuments) && _storage.StockOf(Permissions.Bricks) >= Permissions.BricksToBuild) Teach(Lesson.Monuments);
            });
            day.At(MergeStep, "merge houses", _immigration.MergeHouses);
            day.At(MergeStep, "fires", _fires.Burn);
            day.At(RiskStep, "fire risk", _fires.Update);
            day.At(CrimeStep, "break-ins", _crime.Break);
            return day;
        }

        private static readonly string[] GodNames = ["Osiris", "Ra", "Ptah", "Seth", "Bast"]; // in the phrases of the events

        /// <summary>Half of the times, a god helps with the monuments instead of blessing the city. For a small blessing they have to be far from done.</summary>
        private bool HelpToBuild(int god, bool isGreat)
        {
            int wanted = GodsMayBuild ? _works.Pyramids.HelpWanted : 0;
            if (wanted < (isGreat ? 1 : 2) || _scene.Random.Next(2) == 0) return false;
            Told?.Invoke(new EventNews("pyramid_speedup_title", isGreat ? "pyramid_speedup_announcement" : "pyramid_minor_speedup_announcement",
                $"pyramid_speedup_{GodNames[god]}", default, default, 0, GiftAnswer.None));
            _works.Pyramids.Help(isGreat ? wanted : 1);
            return true;
        }

        // ---- Sounds

        /// <summary>Something was heard in the city.</summary>
        public event Action<CitySound>? Sounded;

        private void Hear(string? file, Figure figure)
        {
            if (file != null) Sounded?.Invoke(new CitySound(file, figure.Fine.X / (float)Figure.CellLength, figure.Fine.Y / (float)Figure.CellLength, CitySounds.CarriesFar(figure.Type)));
        }

        private const int FewEnemies = 15, FewShips = 4;

        /// <summary>There are enough enemies for the music of the battle.</summary>
        public bool IsInvaded => _city.Figures().Count(f => f.InUse && Fighters.IsEnemy(f.Type)) > FewEnemies || _city.Figures().Count(f => f.InUse && Fleets.Has(f.Type)) > FewShips;

        /// <summary>Cells whose image or terrain changed.</summary>
        public event Action<IReadOnlyCollection<(int X, int Y)>>? Changed;
        /// <summary>There are more or fewer people or money.</summary>
        public event Action? StatusChanged;
        /// <summary>One of the first missions gave a lesson, and allows new buildings.</summary>
        public event Action<Lesson>? Taught;
        /// <summary>A building of this type was lost, or its people died. The first fire and collapse come as lessons instead.</summary>
        public event Action<Disaster, int, (int X, int Y)>? Struck;
        /// <summary>The scenario had something happen, such as a request or a new trade route.</summary>
        public event Action<EventNews>? Told;
        /// <summary>Something happened that the message with this number tells, such as what a god did.</summary>
        public event Action<int>? Announced;
        /// <summary>The same, about something in a place of the city.</summary>
        public event Action<int, (int X, int Y)>? AnnouncedAt;
        /// <summary>A request that had to wait can be answered now.</summary>
        public event Action<ScenarioEvent>? RequestReady;
        /// <summary>The line, in the section of texts about warnings, of something that the player should know.</summary>
        public event Action<int>? Warned;
        /// <summary>The goals of the mission were met. Happens once.</summary>
        public event Action? Won;
        /// <summary>The enemies took the city. Happens once, after the message that tells it.</summary>
        public event Action? Lost;
        private bool _isWon, _isLost;

        /// <summary>Advances one step of the clock and everything that depends on it.</summary>
        public TimePassed Advance()
        {
            int people = _city.Population, funds = _city.Funds;
            var passed = _city.AdvanceClock();
            if (_city.HasNewVeterans) TellVeterans();
            if (passed is TimePassed.Month or TimePassed.Year) TurnMonth(passed);
            BeginStep();
            MoveFigures();
            _quakes.Advance();
            _day.Run(_city.CurrentStep);
            EndStep(people, funds);
            return passed;
        }

        private void TurnMonth(TimePassed passed)
        {
            _city.ArrivalsThisMonth = 0;
            _city.ForgetRobberies();
            _finance.TurnMonth();
            if (passed is TimePassed.Year)
            {
                _finance.TurnYear();
                _city.Commerce.TurnYear();
                _ratings.TurnYear();
                _fires.TurnYear();
            }
            _ratings.TurnMonth();
            _monuments.Rate();
            _army.TurnMonth();
            _events.TurnMonth();
            _monthsWithoutComplaint--;
            Simulation.Population.TurnMonth(_city);
        }

        // What comes before the figures move.
        private void BeginStep()
        {
            if (_city.CurrentStep == 0 && _city.CurrentDay == 0) _food.Eat();
            _flood.Advance();
            _farming.Suffer();
            _herds.Advance();
            if (_city.CurrentStep != TradeStep) return;
            if (TellsReadyAtOnce) _events.TellReady();
            _trade.CountRoutes();
            _caravans.Update();
            _ships.Update();
        }

        private void MoveFigures()
        {
            foreach (var figure in _city.Figures())
            {
                if (_ferries.Holds(figure)) continue;
                var before = figure.At;
                _movers.Move(figure);
                if (!figure.InUse || figure.At == before) continue;
                _crime.Meet(figure);
                _combat.Meet(figure);
                if (figure.InUse) _health.Meet(figure);
            }
        }

        // What follows from all that was done, and what is told about it. The people and the funds are those of before the step.
        private void EndStep(int people, int funds)
        {
            _works.Pyramids.ContinueHelp();
            if (_scene.TakeTouched() is { Length: > 0 } cells) Changed?.Invoke(cells);
            if (_city.Population != people || _city.Funds != funds) StatusChanged?.Invoke();
            if (_city.Population >= Permissions.PeopleToFeed) Teach(Lesson.Food);
            for (int i = 0; i < Milestones.Length && _city.Population >= Milestones[i]; i++)
                if (_city.Reach(i)) Announced?.Invoke(FirstMilestone + i);
            if (!_isLost && Defeat.IsLost(_city)) Lose();
            if (!_isWon && Victory.IsWon(_city))
            {
                _isWon = true;
                Won?.Invoke();
            }
        }

        private void Lose()
        {
            _isLost = true;
            if (!_city.IsLost) Announced?.Invoke(CityLost);
            _city.IsLost = true;
            Lost?.Invoke();
        }

        /// <summary>The best soldiers of the mission before want to come back, if the city may build a fort for them.</summary>
        private void TellVeterans()
        {
            _city.HasNewVeterans = false;
            string reason = (IsWaiting(Army.Infantryman, Forts.Infantry), IsWaiting(Army.Archer, Forts.Archers), IsWaiting(Army.Charioteer, Forts.Charioteers)) switch
            {
                (true, true, true)   => "all_three",
                (true, true, false)  => "inf_arch",
                (true, false, true)  => "inf_char",
                (false, true, true)  => "arch_char",
                (true, false, false) => "inf_only",
                (false, true, false) => "arch_only",
                (false, false, true) => "char_only",
                _                    => string.Empty,
            };
            if (reason != string.Empty) Told?.Invoke(new EventNews("troopcarryover_title", "troopcarryover_initial_announcement", $"troopcarryover_{reason}", default, default, 0, GiftAnswer.None));

            bool IsWaiting(int soldier, int fort) => _city.Veterans[soldier] != null && _city.Permissions.Allows(fort);
        }

        /// <summary>Tells when workers start to be missing, but not again too soon.</summary>
        private void ShareWorkers()
        {
            bool hadAll = _city.MissingWorkers <= 0;
            _labor.ShareWorkers();
            if (!hadAll || _city.MissingWorkers <= 0 || _monthsWithoutComplaint > 0) return;
            _monthsWithoutComplaint = MonthsBetweenComplaints;
            Announced?.Invoke(EmployeesNeeded);
        }

        private void Tell(Disaster disaster, Lesson lesson, int type, (int X, int Y) place)
        {
            if (_city.Permissions.WillGive(lesson)) Teach(lesson);
            else Struck?.Invoke(disaster, type, place);
        }

        private void Teach(Lesson lesson)
        {
            if (!_city.Permissions.WillGive(lesson)) return;
            _city.Permissions.Give(lesson);
            Taught?.Invoke(lesson);
        }

        /// <summary>Goes on with the tables of another level of difficulty.</summary>
        public void UseTables(BuildingModels models, TaxTolerance taxes, FigureModels figures)
        {
            _scene.Models  = models;
            _mood.Taxes    = taxes;
            _combat.Models = figures;
        }

        /// <summary>What the taxes of the whole year should come to.</summary>
        public int ExpectedTaxes => _finance.ExpectedTaxes();

        /// <summary>What the wages of the whole year should come to.</summary>
        public int ExpectedPayroll => _finance.ExpectedPayroll;

        /// <summary>Chooses which sectors get workers first, from 1 to 9, or 0 for no preference.</summary>
        public void SetPriority(Sector sector, int priority)
        {
            _city.SetPriority(sector, priority);
            _labor.ShareWorkers();
        }

        /// <summary>As far as prosperity can go with the houses of now.</summary>
        public int HighestProsperity => _ratings.HighestProsperity();
        /// <summary>The houses of each level that the city has.</summary>
        public IReadOnlyList<HousesOfLevel> Houses => HousesOfLevel.Of(_city);

        /// <summary>What builds another of what is in the cell, or null if nothing that the city may have now is there.</summary>
        public BuildTool? ToolAt(int x, int y) => Copying.ToolAt(_scene, x, y) is { } tool && (tool.Kind is not { } kind || Allows(kind.Type)) ? tool : null;

        /// <summary>Whether the workplace in the cell was closed by the player. Null if there is none, or it cannot be closed.</summary>
        public bool? IsClosedAt(int x, int y) => WorkplaceAt(x, y)?.IsClosed;

        /// <summary>Sends the workers of the building away, or looks for others at once.</summary>
        public void CloseAt(int x, int y, bool isClosed)
        {
            if (WorkplaceAt(x, y) is not { } building) return;
            building.IsClosed = isClosed;
            if (isClosed) building.Workers = 0;
            _labor.ShareWorkers();
        }

        private Building? WorkplaceAt(int x, int y) => _map.Contains(x, y) && _city.BuildingAt(x, y) is > 0 and var id
            && Reports.WholeOf(_scene, _city.Building(id), x, y) is var building && _labor.PlacesOf(building) > 0 ? building : null;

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
        /// <summary>Sends what a request asks for. False if there is not enough of it.</summary>
        public bool Answer(ScenarioEvent request) => Changing(() => _events.Answer(request.Number));
        /// <summary>Answers the offer of a gift, by the number of its event. False if it no longer waits for that.</summary>
        public bool Answer(int gift, GiftAnswer answer) => Changing(() => _events.Answer(gift, answer));

        /// <summary>Tells what changes because of the player, and not of the time.</summary>
        private bool Changing(Func<bool> action)
        {
            bool isDone = action();
            _works.Pyramids.ContinueHelp();
            if (_scene.TakeTouched() is { Length: > 0 } cells) Changed?.Invoke(cells);
            if (isDone) StatusChanged?.Invoke();
            return isDone;
        }

        /// <summary>The monuments that the scenario asks for.</summary>
        public IReadOnlyList<MonumentStanding> MonumentsAsked => _monuments.Standing();

        /// <summary>The most loads of a burial provision that can be sent now.</summary>
        public int MostToBury(int resource) => Math.Min(_city.Provisions.Missing(resource), _storage.StockFor(StoreUsers.Tombs, resource) / Carts.Load);

        /// <summary>Sends loads of a burial provision from the storage yards to the tombs. False if there is nothing to send.</summary>
        public bool Bury(int resource, int loads) => Changing(() =>
        {
            loads = Math.Min(loads, MostToBury(resource));
            if (loads <= 0) return false;
            _storage.TakeFromYards(StoreUsers.Tombs, resource, loads * Carts.Load);
            _city.Provisions.Add(resource, loads);
            _works.Tombs.FinishAll();
            _monuments.Rate();
            return true;
        });

        /// <summary>The city may build it now. Monuments are limited to those the scenario asks for.</summary>
        public bool Allows(int type) => _city.Permissions.Allows(type) && _monuments.Allows(type) && _complexes.Allows(type);

        /// <summary>What keeps the city from building this obelisk now, or null.</summary>
        public BuildResult? WhyNoObelisk(Obelisk obelisk) => _works.Obelisks.UnderWay != null ? BuildResult.ObeliskUnderWay
            : _works.Obelisks.HasGraniteFor(obelisk) ? null : obelisk == Obelisk.Small ? BuildResult.NoGraniteForSmallObelisk : BuildResult.NoGraniteForLargeObelisk;

        /// <summary>What keeps the city from building a sun temple now, or null.</summary>
        public BuildResult? WhyNoSunTemple() => _works.SunTemples.UnderWay != null ? BuildResult.SunTempleUnderWay : _works.SunTemples.HasSandstone ? null : BuildResult.NoSandstoneForSunTemple;
        public bool HasSandstoneForMausoleum => _works.Mausoleums.HasSandstone;
        /// <summary>Lines of the section of warnings about what a building that was just placed will not get.</summary>
        public IReadOnlyList<int> WarningsAbout(int type) => new Supplies(_scene, _storage, CanMake).WarningsAbout(type);
        public IReadOnlyList<int> WarningsAboutHouses() => new Supplies(_scene, _storage, CanMake).WarningsAboutHouses();

        /// <summary>There is some of it in the storage yards for the monuments.</summary>
        public bool HasForMonuments(int resource) => _storage.StockFor(StoreUsers.Monuments, resource) > 0;

        /// <summary>What there is to know about a cell.</summary>
        public Report ReportOn(int x, int y) => Reports.About(_scene, x, y, Goods);

        /// <summary>The special orders of the building in the cell, or null if it takes none.</summary>
        public Instructions? InstructionsAt(int x, int y)
        {
            var building = _city.Building(_city.BuildingAt(x, y));
            if (building.Type == BuildingCatalog.StorageSpace)
                building = _city.Buildings().First(b => b.Type == BuildingCatalog.StorageYard && CityScene.SquareFrom(b).Contains((x, y)));
            return Instructions.For(_city, building, Goods);
        }

        /// <summary>The company that has its fort, its standard or a soldier in the cell, or null.</summary>
        public CompanyOrders? CompanyAt(int x, int y) => _army.CompanyAt(x, y) is { } company ? new CompanyOrders(_city, _army, company) : null;

        /// <summary>The ship of the city in a cell of the river, or beside it, or null.</summary>
        public ShipOrders? ShipAt(int x, int y)
        {
            if (!_map.Contains(x, y) || (_map.TerrainAt(x, y) & Terrain.Water) == 0) return null;
            return Paths.Directions.Prepend((X: 0, Y: 0)).Select(side => (X: x + side.X, Y: y + side.Y)).Where(at => _map.Contains(at.X, at.Y))
                .SelectMany(at => _city.FiguresAt(at.X, at.Y)).Where(figure => Navy.Has(figure.Type) && !figure.IsHidden && figure.Action != Navy.Sinking)
                .Select(ship => new ShipOrders(_city, _navy, _army, ship)).FirstOrDefault();
        }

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
        /// <summary>Sends the chosen companies and warships to the battles that wait. False if there is nobody or nowhere to go.</summary>
        public bool SendTroops() => _events.SendTroops();
        public Threat Threat => _events.Threat;

        /// <summary>The corner of the ferry landing in the cell, if it has none on the other bank.</summary>
        public (int X, int Y)? LoneFerryAt(int x, int y) => _ferries.AloneAt(x, y);
        /// <summary>The landings in these cells are for one another from now on.</summary>
        public void JoinFerries((int X, int Y) one, (int X, int Y) other) => _ferries.Join(one, other);

        /// <summary>There are enemies in the city.</summary>
        public bool IsUnderAttack => _invasions.AreHere;

        /// <summary>Someone stands in the cell, or is walking into it.</summary>
        public bool IsOccupied(int x, int y) => _city.FiguresAt(x, y).Any();

        /// <summary>The game that rests in these cells walks out of them. The original leaves it in the way.</summary>
        public void MakeRoom(IReadOnlyCollection<(int X, int Y)> cells) => _hunting.MakeRoom(cells);
        public bool IsIndestructible(int x, int y) => _city.BuildingAt(x, y) is not 0 and var id && _city.Building(id).Type == BuildingCatalog.Pharos;

        /// <summary>All the cells of the monument that is there, with its way in and its causeway, or null.</summary>
        public IReadOnlyCollection<(int X, int Y)>? MonumentAt(int x, int y) => _monuments.CellsAt(x, y);

        /// <summary>Creates or deletes the buildings of the cells the player changed.</summary>
        public void OnBuilt(IReadOnlyCollection<(int X, int Y)> cells, BuildingKind? placed)
        {
            if (placed != null && _monuments.Build(placed.Type, cells)) return;
            int before = _city.Population;
            bool changesRiver = false;
            bool losesMonument = false;
            foreach (var (x, y) in cells.OrderBy(at => at.Y).ThenBy(at => at.X))
            {
                changesRiver |= (_map.TerrainAt(x, y) & Terrain.Water) != 0;
                bool built = (_map.TerrainAt(x, y) & Terrain.Building) != 0;
                int id     = _city.BuildingAt(x, y);
                if (id != 0 && !built)
                {
                    losesMonument |= _monuments.Counts(_city.Building(id));
                    Demolish(_city.Building(id));
                }
                if (id != 0 || !built) continue;

                if (_map.ImageAt(x, y) == Construction.Lot) _growth.Create(x, y);
                else if (Venues.Find(_map, x, y) is { Type: not BuildingCatalog.FestivalSquare } venue) _entertainment.Build(venue);
                else if (TempleComplex.Find(_map, x, y) is { } complex) _complexes.Build(complex);
                else if (Gatehouse.Find(_map, x, y) is { } gate) CreateGatehouse(gate);
                else if (_map.CellAt(x, y) is { PieceX: 0, PieceY: 0 } && BuildingCatalog.DrawnWith(_map.ImageAt(x, y)) is { } kind)
                    Create((BuildingCatalog.IsFarm(kind.Type) || Forts.Has(kind.Type)) && placed != null ? placed : kind, x, y);
            }
            _complexes.Look();
            if (losesMonument) _monuments.Rate();
            if (changesRiver) _ferries.Update();
            if (_city.Population != before) StatusChanged?.Invoke();
        }

        /// <summary>The people of a house go to look for another one.</summary>
        private void Demolish(Building building)
        {
            if (building.IsHouse) _immigration.Evict(building, building.Population);
            if (!_monuments.Remove(building)) _scene.Remove(building);
        }

        private void Create(BuildingKind kind, int x, int y)
        {
            if (Forts.Has(kind.Type))
            {
                _army.Build(kind, x, y);
                return;
            }
            if (_city.NewBuilding() is not { } building) return;
            if (kind.Type == BuildingCatalog.StorageYard)
            {
                building.Create(kind.Type, x, y, 1, _map);
                _city.SetBuildingAt(x, y, building.Id);
                _storage.Build(building);
                GiveOrders(building);
                return;
            }
            building.Create(kind.Type, x, y, kind.Size, _map);
            if (kind.Type == BuildingCatalog.FestivalSquare)
            {
                _city.Square = (x, y);
                _entertainment.Locate(building, x, y);
            }
            if (Obelisk.OfType(kind.Type) != null) _works.Obelisks.Start(building);
            GiveOrders(building);
            if (BuildingCatalog.IsFarm(kind.Type)) _scene.Show(building, _farming.LookOf(building));
            for (int row = 0; row < kind.Size; row++)
                for (int column = 0; column < kind.Size; column++) _city.SetBuildingAt(x + column, y + row, building.Id);
        }

        private void CreateGatehouse((int X, int Y, bool IsTurned) gate)
        {
            if (_city.NewBuilding() is not { } building) return;
            building.Create(BuildingCatalog.Gatehouse, gate.X, gate.Y, Gatehouse.TowerSize, _map);
            building.Side = gate.IsTurned ? 1 : 0;
            foreach (var at in CityScene.SquareFrom(building)) _city.SetBuildingAt(at.X, at.Y, building.Id);
        }

        /// <summary>Granaries and storage yards take what the mission makes and what other cities may sell.</summary>
        private void GiveOrders(Building building)
        {
            if (building.Type == BuildingCatalog.Bazaar) _city.AddOrders(building, null);
            if (building.Type is not (BuildingCatalog.Granary or BuildingCatalog.StorageYard)) return;
            _city.AddOrders(building, Enumerable.Range(1, Commerce.Resources - 1).Where(resource => _city.Commerce.CanBuy(resource) || CanMake(resource))
                .Where(resource => resource <= Building.FoodKinds == (building.Type == BuildingCatalog.Granary)).ToHashSet());
            if (StoresStartClosed) _city.OrdersOf(building)?.RefuseAll();
        }

        private void FindRoads()
        {
            var distances = Paths.DistancesFrom(_map, _city.Scenario.Entry, by: Crossing.OwnBoat);
            var networks  = Paths.RoadNetworks(_map);
            _works.Alexandria.FindDoors(distances);
            foreach (var building in _city.Buildings().Where(b => b.Type == BuildingCatalog.BurningRuin || !b.IsHouse && _scene.Models[b.Type].Employees > 0 && !TempleComplex.IsAnotherHall(b)))
            {
                var road = building.Type == BuildingCatalog.BurningRuin // it may be in the middle of what was a large building
                    ? Paths.RoadNear(_map, building.X, building.Y, building.Size)
                    : TempleComplex.Has(building.Type) ? Paths.RoadAlong(_map, TempleComplex.AroundOf((building.X, building.Y), building.Side == TempleComplex.Standing), networks)
                    : Paths.RoadBeside(_map, building.X, building.Y, building.Type == BuildingCatalog.StorageYard ? BuildingCatalog.Find(building.Type)!.Size : building.Size, networks);
                bool isFlooded = BuildingCatalog.Find(building.Type)?.Site is not (Site.Shore or Site.Bank) && (_map.TerrainAt(building.X, building.Y) & Terrain.Water) != 0;
                building.EntryDistance = road is { } at && !isFlooded ? distances[at.X, at.Y] : 0;
                building.Road          = building.EntryDistance > 0 ? road!.Value : (0, 0);
                if (building.Type == BuildingCatalog.StorageYard) _storage.ShareRoad(building);
            }
        }

        private void SendWalkers()
        {
            foreach (var building in _city.Buildings().Where(b => !b.IsHouse))
            {
                _surroundings.Dress(building);
                if (!building.HasRoad) continue;
                building.ForgetGone(_city);
                _labor.SendRecruiter(building);
                _services.Send(building);
                _hunting.Send(building);
                _reeds.Send(building);
                _wood.Send(building);
                _food.Send(building);
                _entertainment.Send(building);
                _farming.Send(building);
                _farming.Reap(building);
                _monuments.Send(building);
                _works.Tombs.SendArtisans(building);
                _industry.Send(building);
                _docks.Send(building);
                _army.Train(building);
            }
        }
    }
}
