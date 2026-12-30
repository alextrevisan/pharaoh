using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Something that a person says, and the overseer who knows more about it, if any.</summary>
    public readonly record struct Saying(GameTextLine Text, Overseer? Expert);

    /// <summary>What people tell when the player asks them: about their work or, if there is nothing to tell, about what worries the city.</summary>
    internal static class Speech
    {
        // The worries, in the order of their lines in the section of each type.
        internal const int Topics = 8;
        private const int Sickness = 0, Hunger = 1, Defense = 2, Vacancies = 3, Neglect = 4, Reputation = 5, Idleness = 6, Boredom = 7, Fair = 8, Good = 9;
        // Weights of each worry, and that of those who do not worry about it.
        internal const int Calm = 1;
        private const int Slight = 4, Serious = 6, Grave = 8;

        private static readonly Overseer[] Experts =
            [Overseer.Health, Overseer.Chief, Overseer.Military, Overseer.Workers, Overseer.Temples, Overseer.Ratings, Overseer.Workers, Overseer.Diversions];

        private const int FirstGodSection = 230, Priest = FigureType.Priest, Physician = FigureType.Physician, Herbalist = FigureType.Herbalist, Embalmer = FigureType.Embalmer, Protester = FigureType.Protester,
            TaxCollector = FigureType.TaxCollector, Architect = FigureType.Architect, Magistrate = FigureType.Magistrate, Plagued = FigureType.Plagued;
        private const int GameSection = 210, OstrichSection = 209, AntelopeSection = 208, FarAway = 25;
        private static readonly Dictionary<int, int> Sections = new()
        {
            [Figure.Immigrant] = 202, [Figure.Emigrant] = 203, [Figure.Homeless] = 204, [Carts.Man] = 222, [Figure.Recruiter] = 213, [TaxCollector] = 245, [Architect] = 243,
            [Industry.YardMan] = 222, [Fires.Marshal] = 242, [Entertainment.Juggler] = 226, [Entertainment.Musician] = 227, [Entertainment.Dancer] = 228, [Entertainment.Player] = 229, [Caravans.Leader] = 225, [Ships.Ship] = 224, [Caravans.Donkey] = 225,
            [Crime.Thief] = 205, [TombRobbers.Robber] = 248, [Fishing.Boat] = 211, [Food.Trader] = 220, [FigureType.Teacher] = 235, [FigureType.Librarian] = 236, [FigureType.Dentist] = 238, [Physician] = 239, [Herbalist] = 241, [Embalmer] = 240,
            [Docks.Docker] = 222, [Food.Buyer] = 219, [FigureType.Scribe] = 207, [Sentries.Sentry] = 252, [Food.Boy] = 221, [Gathering.TreeCutter] = 214, [Navy.Transport] = 250, [Navy.Warship] = 249,
            [Monuments.Carpenter] = 216, [Monuments.Bricklayer] = 217, [Monuments.Stonemason] = 218, [Farming.Peasant] = 212, [FigureType.WaterCarrier] = 237, [Crime.Constable] = 244, [Magistrate] = 246,
            [Gathering.ReedCutter] = 215, [Monuments.Puller] = 212, [Plagued] = 206, [Entertainment.Zookeeper] = 309, [RoyalTombs.Artisan] = 247,
        };
        // Those that also talk about the city.
        private static readonly int[] Citizens =
        [
            Figure.Recruiter, TaxCollector, FigureType.Marshal, FigureType.Juggler, FigureType.Musician, FigureType.Dancer, FigureType.SenetPlayer, Priest, FigureType.Teacher, FigureType.Librarian,
            FigureType.Dentist, Physician, Embalmer, FigureType.Worker, FigureType.BazaarBuyer, FigureType.Scribe, FigureType.WaterCarrier, FigureType.Constable, Magistrate, FigureType.Zookeeper,
        ];

        /// <summary>What it says first, and then what it says each time that the player wants to know more.</summary>
        public static IReadOnlyList<Saying> Of(CityScene scene, Figure figure, Func<int, int> roll)
        {
            if (SectionOf(scene.City, figure) is not { } section) return [];
            var (line, expert) = AboutWork(scene, figure);
            if (!Citizens.Contains(figure.Type)) return line is { } work ? [new(new GameTextLine(section, work), expert)] : [];

            int[] worries = Worries(scene);
            int first     = line ?? Choose(worries, roll);
            var more      = Enumerable.Range(0, Topics).Where(topic => topic != first && worries[topic] > Calm).OrderByDescending(topic => worries[topic]);
            return [new(new GameTextLine(section, first), line != null ? expert : ExpertOn(first)), .. more.Select(topic => new Saying(new GameTextLine(section, topic), ExpertOn(topic)))];
        }

        private static Overseer ExpertOn(int topic) => topic < Topics ? Experts[topic] : Overseer.Chief;

        /// <summary>At random, but what is worse comes more often.</summary>
        internal static int Choose(int[] worries, Func<int, int> roll)
        {
            if (worries.All(worry => worry <= Calm)) return Good;
            int left = roll(worries.Sum());
            for (int topic = 0; topic < Topics; topic++)
                if ((left -= worries[topic]) < 0) return worries[topic] <= Calm ? Fair : topic;
            return Fair;
        }

        internal static int[] Worries(CityScene scene)
        {
            var city    = scene.City;
            var sectors = Enumerable.Range(0, WorkforceRecord.Sectors).Select(each => (Sector)each).ToArray();
            int needed  = sectors.Sum(city.Workforce.NeededIn), employed = sectors.Sum(city.Workforce.EmployedIn);
            var homes   = city.Buildings().Where(b => b.IsHouse).ToArray();
            int shows   = homes.Length > 0 ? homes.Sum(b => b.Entertainment) / homes.Length : 0;
            int angriest = Enumerable.Range(0, BuildingCatalog.Gods).Min(god => city.Gods.DivineOf(Divine.Mood, god));
            bool isUndefended = IsUndefended(city);
            // Whoever saw the army of the Pharaoh does not talk about it.
            bool wasPunished  = city.Events.All.Any(each => each.Kind == EventKind.Invasion && each.Trigger.HasFlag(EventTrigger.KingdomFavor | EventTrigger.Spent));

            int[] worries =
            [
                city.Ratings.Health switch { < 20 => Grave, < 30 => Serious, < 40 => Slight, _ => Calm },
                Population.Of(scene).MonthsOfFood switch { < 1 => Serious, < 2 => Slight, _ => Calm },
                isUndefended ? Grave : Calm,
                needed == 0 ? Calm : (100 - employed * 100 / needed) switch { > 20 => Grave, > 10 => Serious, > 5 => Slight, _ => Calm },
                angriest switch { <= 20 => Serious, <= 30 => Slight, _ => Calm },
                wasPunished ? 0 : city.Ratings.Kingdom switch { <= 0 => Grave, < 20 => Serious, < 40 => Slight, _ => Calm },
                city.Population == 0 ? Calm : (city.Workforce.Unemployed * 100 / city.Population) switch { > 17 => Grave, > 10 => Serious, > 5 => Slight, _ => Calm },
                shows switch { <= 0 => Serious, < 20 => Slight, _ => Calm },
            ];
            // Nobody misses jobs and workers at the same time.
            if (worries[Vacancies] == Calm) worries[Vacancies] = 0;
            else if (worries[Idleness] == Calm) worries[Idleness] = 0;
            return worries;
        }

        /// <summary>An army has been announced and has not come yet, and not because of the Pharaoh or of something else.</summary>
        /// <summary>An army comes, and the city has no troops of its own nor warships.</summary>
        internal static bool IsUndefended(SavedCity city) => IsArmyComing(city) && !city.OwnCompanies().Any() && city.Figures().All(f => f.Type != Navy.Warship);

        private static bool IsArmyComing(SavedCity city)
        {
            int now = (city.CurrentYear - city.Scenario.StartYear) * CityClock.MonthsPerYear + city.CurrentMonth;
            return city.Events.All.Any(each => each.Kind == EventKind.Invasion && (each.Trigger & (EventTrigger.OnlyByEvent | EventTrigger.KingdomFavor)) == 0
                && now - (each.Year * CityClock.MonthsPerYear + each.Month) is >= 0 and var months && months <= each.Months);
        }

        private static int? SectionOf(SavedCity city, Figure figure) => Celebrants.RoleOf(figure) switch
        {
            Priest when BuildingCatalog.GodOf(city.Building(figure.Building).Type) is { } god => FirstGodSection + god,
            Hunting.Hunter => Hunting.QuarryOf(city) switch { Hunting.Ostrich => OstrichSection, Hunting.Antelope => AntelopeSection, _ => GameSection },
            _              => Sections.TryGetValue(Celebrants.RoleOf(figure), out int section) ? section : null,
        };

        /// <summary>The line about what it is doing, or null, and who knows more.</summary>
        private static (int? Line, Overseer? Expert) AboutWork(CityScene scene, Figure figure)
        {
            const Overseer trade = Overseer.Commerce, works = Overseer.Monuments, chief = Overseer.Chief;
            var city   = scene.City;
            int action = (int)figure.Action;
            switch (figure.Type)
            {
                case Figure.Immigrant: return (NextOf(figure, 3), null);
                case Figure.Emigrant:
                    return (Complaint)city.People[PeopleFact.Complaint] switch
                    {
                        Complaint.Food => (1, Overseer.Workers), Complaint.Jobs => (0, Overseer.Workers), Complaint.Taxes => (2, Overseer.Treasury), _ => (3, Overseer.Workers),
                    };
                case Figure.Homeless: return (NextOf(figure, 2), chief);
                case Crime.Thief:     return (NextOf(figure, 4), chief);
                case TombRobbers.Robber: return (NextOf(figure, 2), works);
                case Plagued:         return (0, Overseer.Health);
                case Hunting.Hunter:  return (figure.Action == Hunting.Carrying ? 1 : 0, null);
                case Fishing.Boat:
                    return (figure.Action switch { Fishing.New or Fishing.Moored => 2, Fishing.GoingToWharf or Fishing.Returning => 1, Fishing.GoingToFish or Fishing.AtWork => 0, _ => null }, null);
                case Farming.Peasant:
                    return DoFarmsWait(scene) ? (11, null) : figure.Action is >= Monuments.ToYard and not ((FigureAction)24 or (FigureAction)25 or (FigureAction)27 or (FigureAction)28 or (FigureAction)29)
                        ? (12, works) : (null, null);
                case Monuments.Puller: return (12, works);
                case Figure.Recruiter: return (city.Workforce.Unemployment > 5 ? 10 : city.Workforce.Missing > 5 ? 11 : null, null);
                case Gathering.TreeCutter or Gathering.ReedCutter: return (action == 11 ? 1 : 0, trade);
                case Monuments.Bricklayer: return (action == 10 ? 0 : 1, works);
                case Monuments.Carpenter or Monuments.Stonemason or RoyalTombs.Artisan: return (action == 9 ? 0 : 1, works);
                case Food.Buyer:  return action switch { 8 => (10, trade), 9 => (11, trade), _ => (null, null) };
                case Food.Trader: return (figure.Action == FigureAction.Returning ? 0 : 1, trade);
                case Food.Boy:    return (NextOf(figure, 3), trade);
                case Carts.Man:
                    return action == 8 ? figure.Amount == 0 ? (null, null) : LacksStoreStaff(scene, figure.Resource) ? (0, Overseer.Workers) : (1, null) : (action is >= 9 and <= 11 && GoesFar(figure) ? 2 : null, null);
                case Industry.YardMan: return (action == 8 && figure.Amount > 0 ? 1 : action == 9 && GoesFar(figure) ? 2 : null, null);
                case Docks.Docker:     return (action is 11 or 12 && GoesFar(figure) ? 2 : null, trade);
                case Ships.Ship:       return (LineOfShip(city, figure), trade);
                case Caravans.Leader or Caravans.Donkey:
                    return (figure.Action == Caravans.Leaving && city.TraderLoads(figure.Trader) == (0, 0) ? 0 : 2 + NextOf(figure, 2), trade);
                case Celebrants.Celebrant: return (10, Overseer.Temples);
                case Priest:       return LineOfPriest(scene, figure);
                case Physician:    return (city.Ratings.Health < 40 ? 10 : null, Overseer.Health);
                case Embalmer:     return (city.Ratings.Health < 30 ? 10 : null, Overseer.Health);
                case Herbalist:    return (1, Overseer.Health);
                case Fires.Marshal: return (action == 13 ? NextOf(figure, 13) : null, null);
                case Architect:    return (10, null);
                case Crime.Constable:
                    if (figure.Action == Combat.Fighting)
                        return (new[] { figure.FirstFoe, figure.SecondFoe }.Any(foe => foe > 0 && city.Figure(foe).Type is Crime.Thief or Protester) ? 13 : 14 + NextOf(figure, 4), chief);
                    return SeesCrime(scene, figure) ? (11, chief) : (10, null);
                case Magistrate:   return SeesCrime(scene, figure) ? (13, chief) : (12, null);
                case TaxCollector:
                    if (city.Accounts.Registered < 50) return (10, Overseer.Treasury);
                    int best = HousesNear(scene, figure).Select(b => b.Level).DefaultIfEmpty(0).Max();
                    return (best >= 7 ? 11 : best >= 1 ? 12 : null, Overseer.Treasury);
                case Sentries.Sentry:
                    return (Enemies(city) switch { 0 => 0, _ when IsArmyComing(city) => 1, <= 10 => 2, <= 30 => 3, _ => null }, Overseer.Military);
                case Navy.Warship:
                    if (Enemies(city) > 0 && action is 10 or 12) return (action == 10 ? 0 : 1, Overseer.Military);
                    return (HasEnemyShips(city) ? 2 : IsArmyComing(city) ? 3 : 4, Overseer.Military);
                case Navy.Transport:
                    return (Enemies(city) > 0 && action == 10 ? 0 : HasEnemyShips(city) ? 1 : IsArmyComing(city) ? 2 : 3, Overseer.Military);
                default: return (null, null);
            }
        }

        private static int LineOfShip(SavedCity city, Figure ship)
        {
            const int sees = 0, waits = 1, isIdle = 2, trades = 3, isRich = 4;
            if (ship.Action == Ships.Leaving) return city.TraderLoads(ship.Trader) == (0, 0) ? isIdle : isRich;
            if (ship.Action != Ships.Moored) return trades;
            var dockers = city.Figures().Where(f => f.Type == Docks.Docker && f.Building == ship.Target).Select(f => (int)f.Action).ToArray();
            return dockers.Any(action => action is 9 or 11 or 14 or 15) ? waits : dockers.Any(action => action is 10 or 12 or 13 or 16) ? sees : isIdle;
        }

        private static (int? Line, Overseer? Expert) LineOfPriest(CityScene scene, Figure priest)
        {
            var city   = scene.City;
            var temple = city.Building(priest.Building);
            return BuildingCatalog.GodOf(temple.Type) switch
            {
                0 when city.Land.River(River.Season) != 0 && city.Land.River(River.Next) < 60 => (11, Overseer.Chief),
                1 when city.Ratings.Kingdom < 20 => (11, Overseer.Ratings),
                2 when city.Workforce.Missing > 10 => (11, Overseer.Workers),
                3 when IsArmyComing(city) => (11, Overseer.Military),
                4 when temple.Altars is 2 or 3 => (13, Overseer.Health),
                4 when city.People.Mood < 60 => (11, Overseer.Chief),
                4 when city.Buildings().Where(b => b.IsHouse).Select(b => (int)b.Entertainment).DefaultIfEmpty(0).Average() < 60 => (12, Overseer.Diversions),
                _ => (null, null),
            };
        }

        // They do not repeat themselves until they have told everything.
        private static int NextOf(Figure figure, int lines) => figure.TimesAsked = (byte)((figure.TimesAsked + 1) % lines);

        private static bool GoesFar(Figure figure) =>
            Math.Max(Math.Abs(figure.Destination.X - figure.Source.X), Math.Abs(figure.Destination.Y - figure.Source.Y)) >= FarAway;

        private static IEnumerable<Building> HousesNear(CityScene scene, Figure figure)
        {
            const int reach = 2;
            var ids = new HashSet<int>();
            for (int y = figure.At.Y - reach; y <= figure.At.Y + reach; y++)
                for (int x = figure.At.X - reach; x <= figure.At.X + reach; x++)
                    if (scene.Map.Contains(x, y)) ids.Add(scene.City.BuildingAt(x, y));
            return ids.Where(id => id > 0).Select(id => scene.City.Building(id)).Where(b => b is { IsHouse: true, Population: > 0 });
        }

        private static bool SeesCrime(CityScene scene, Figure figure) => HousesNear(scene, figure).Any(b => b.CrimeRisk >= 100);

        /// <summary>A granary or a storage yard would take the goods if it had all its workers.</summary>
        private static bool LacksStoreStaff(CityScene scene, int resource) => scene.City.Buildings().Any(b => b is { HasRoad: true, Workers: > 0 }
            && (b.Type == BuildingCatalog.StorageYard || b.Type == BuildingCatalog.Granary && resource <= Building.FoodKinds)
            && scene.City.Accepts(b, resource) && !scene.HasAllStaff(b));

        private static int Enemies(SavedCity city) => city.Figures().Count(f => Fighters.IsEnemy(f.Type));
        private static bool HasEnemyShips(SavedCity city) => city.Figures().Any(f => Fleets.Has(f.Type));

        private static bool DoFarmsWait(CityScene scene)
        {
            if (new Flood(scene).IsSeason) return false;
            var expected = scene.City.Figures().Where(f => f.Type == Farming.Peasant).Select(f => f.Target).ToHashSet();
            return scene.City.Buildings().Any(b => BuildingCatalog.IsFarm(b.Type) && b.DaysOfWork == 0 && scene.IsOnFloodplain(b) && !expected.Contains(b.Id));
        }
    }
}
