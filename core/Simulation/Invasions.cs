using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The armies that attack the city: how they arrive, what each company goes for, and how its people get there,
    /// tearing down what is in the way.
    /// </summary>
    internal class Invasions(CityScene scene, Walking walking, Combat combat, Fires fires)
    {
        private const FigureAction Fleeing = (FigureAction)3, Forming = (FigureAction)9, Marching = (FigureAction)11, Chasing = (FigureAction)12;

        private const int MostPeople = 150, RandomPoint = 8;
        private const int StepsPerPlace = 10, PlacesPerCompany = 20;
        private const int UsualPace = 12, StepsToLookAgain = 50, StepsToTryAgain = 10;
        private const int Near = 16, Far = 32, Reckless = 2, SpotReach = 4, RoomReach = 10;
        private const int CommandsToGather = 32, FirstMarch = 4, OldAge = 45, MostLost = 48;
        private const int CostOfBuilding = 10, CostOfWall = 40; // for the way of an army, in cells
        private const int StepsPerHit = 4, HitsToTear = 10, HitsForWall = 200, HitsForTower = 400;
        private const int RandomKind = 4, AttackKinds = 4;

        // By difficulty, in percent.
        private static readonly int[] SizeOf = [40, 60, 80, 100, 120];

        // Armies walk around these, which cannot be torn down.
        private static readonly int[] Lasting = [99, 88, 89, 93, 183, 210, 207, 208, 222, 213, 225, 230, 227, 229, 234, 235, 236, 228, 215, 136];

        // What each kind of attack goes for: food, money, the best buildings and the troops. The first ones come first.
        private static readonly int[][] Targets =
        [
            [71, 72, 70, 191, 193, 190, 102, 103, 100, 101, 105, 194, 224, 104, 196],
            [85, 84, 87, 86, 184, 187, 188, 189],
            [187, 188, 189, 79, 78, 77, 29, 28, 27, 26, 25, 24, 23, 22, 21, 20, 19, 18, 17, 16, 15, 14, 13, 12, 11, 10],
            [94, 185, 186, 55],
        ];
        private static readonly int[] AnyTarget =
        [
            187, 188, 189, 79, 78, 77, 29, 28, 27, 26, 25, 85, 84, 32, 33, 98, 65, 66, 67, 68, 69, 87, 86, 184, 30, 31, 47, 46, 53, 51, 24, 23, 22, 21, 20, 206,
            114, 177, 178, 179, 231, 113, 112, 111, 110, 71, 72, 70, 74, 75, 76, 60, 61, 62, 63, 64, 34, 36, 37, 35, 94, 185, 186, 19, 18, 17, 16, 15, 49, 106, 107,
            216, 161, 217, 162, 109, 108, 90, 102, 103, 104, 101, 100, 194, 105, 224, 55, 81, 180, 92, 14, 13, 12, 11, 10,
        ];

        // Where the companies that came together walk, from the first one.
        // They keep to the side of the first one and behind it: for a horde and for lines, that go north and that go south.
        private static readonly (int X, int Y)[][] HordeWaves =
            [[(0, 0), (-3, 0), (3, 0), (-8, 0), (8, 0), (-3, 8), (3, 8)], [(0, 0), (-3, 0), (3, 0), (-8, 0), (8, 0), (-3, -8), (3, -8)]];
        private static readonly (int X, int Y)[][] LineWaves =
            [[(0, 0), (-6, 0), (6, 0), (-6, 2), (6, 2), (-2, 4), (4, 6)], [(0, 0), (-6, 0), (6, 0), (-6, -2), (6, -2), (-4, -6), (4, -6)]];

        private readonly SavedCity _city = scene.City;

        /// <summary>The enemies are about to bring this building down.</summary>
        public event Action<Building>? Razing;
        private readonly Dictionary<(int X, int Y), int> _hits = new();
        private readonly HashSet<int> _reckless = []; // the invasions that found few soldiers, and forget about them

        private IEnumerable<Company> Armies => _city.AllCompanies().Where(company => company is { IsArmy: true, IsOurs: false });

        /// <summary>There are enemies in the city.</summary>
        public bool AreHere => Armies.Any();

        /// <summary>The first company of the last army that an event sent, if it is in the city.</summary>
        public Company? LastOf(int number) => Armies.Where(company => company.Event == number).OrderByDescending(company => company.Invasion).Select(company => (Company?)company).FirstOrDefault();

        // ---- Arrival

        /// <summary>The army of an event arrives. False if there is no way for it to.</summary>
        public bool Arrive(ScenarioEvent each)
        {
            int size = Math.Min(MostPeople, each.Amount * SizeOf[_city.Difficulty] / 100);
            if (size <= 0 || PlaceFor(each.Route) is not { } point) return false;
            if (_city.BuildingAt(point.X, point.Y) is not 0 and var id && Tearable(_city.Building(id)) is { } inTheWay) fires.Raze(inTheWay);
            return Land((ArmyKind)each.Item, size, point, each.AttackKind, each.Number) > 0;
        }

        /// <summary>So many soldiers of an army appear one after the other. Returns the steps until the last one, or zero if there is no room for more companies.</summary>
        public int Land(ArmyKind army, int size, (int X, int Y) point, int attackKind, int number)
        {
            int[] types = army switch
            {
                ArmyKind.Bedouin => [Fighters.Bedouin],
                ArmyKind.Foreign => [Fighters.ForeignInfantryman, Fighters.ForeignArcher, Fighters.ForeignCharioteer],
                _                => [Fighters.EgyptianInfantryman, Fighters.EgyptianArcher, Fighters.EgyptianCharioteer],
            };
            int invasion = Armies.Select(company => company.Invasion).DefaultIfEmpty().Max() + 1, wave = 0, left = size, last = 0;
            int attack   = attackKind == RandomKind ? scene.Random.Next(AttackKinds) : Math.Clamp(attackKind, 0, AttackKinds - 1);
            int side     = SideToward(point);
            var kinds    = types.Select(type => (Type: type, Share: combat.ModelOf(type).Share)).Where(kind => kind.Share > 0).ToArray();
            for (int i = 0; i < kinds.Length; i++)
            {
                int people = i == kinds.Length - 1 ? left : Math.Min(left, size * kinds[i].Share / 100);
                left -= people;
                int companies = people switch { 0 => 0, <= Company.Most => 1, <= 2 * Company.Most => 2, _ => 3 };
                for (int part = 0; part < companies; part++)
                    if (!Bring(kinds[i].Type, people / companies + (part == 0 ? people % companies : 0))) return last;
            }
            return last;

            bool Bring(int type, int people)
            {
                if (_city.NewCompany(Company.FirstEnemy) is not { } company) return false;
                company.Attack(type, point, side, attack, number, invasion, wave);
                for (int i = 0; i < people; i++)
                {
                    if (walking.Appear(type, point, Forming) is not { } soldier) break;
                    soldier.Oppose();
                    soldier.Company   = company.Id;
                    soldier.Direction = (byte)side;
                    soldier.Wait      = last = (i + wave * PlacesPerCompany + 1) * StepsPerPlace;
                    soldier.IsHidden  = true;
                }
                wave++;
                return true;
            }
        }

        /// <summary>
        /// The place of a route of the events: 1 to 7 by land, 8 for any of those, and 9 to 16 by the river. If the map does not
        /// have it, the next one that it has.
        /// </summary>
        public (int X, int Y)? PointFor(int route)
        {
            const int kinds = 8;
            bool isByRiver = route is >= ScenarioEvent.FirstRiverRoute and <= ScenarioEvent.LastRiverRoute;
            var points = _city.Scenario.InvasionPoints.Skip(isByRiver ? kinds : 0).Take(kinds).ToArray();
            int known  = points.Count(IsKnown);
            int first  = route == RandomPoint ? scene.Random.Next(known <= 2 ? 2 : known <= 4 ? 4 : kinds) : Math.Max(0, route - 1) % kinds;
            return Enumerable.Range(0, kinds).Select(i => ((int X, int Y)?)points[(first + i) % kinds]).FirstOrDefault(point => IsKnown(point!.Value));

            bool IsKnown((int X, int Y) at) => scene.Map.Contains(at.X, at.Y) && at != (0, 0);
        }

        private (int X, int Y)? PlaceFor(int route)
        {
            foreach (var at in new[] { PointFor(route), _city.Scenario.Exit, _city.Scenario.Entry })
                if (at is { } point && scene.Map.Contains(point.X, point.Y) && Passage(point) is >= 0) return point;
            return null;
        }

        public int SideToward((int X, int Y) from)
        {
            int middle = scene.Map.Size / 2;
            int side   = Array.IndexOf(Paths.Directions, (Math.Sign(middle - from.X), Math.Sign(middle - from.Y)));
            return Math.Max(0, side);
        }

        // ---- What they can walk over

        /// <summary>Someone can stand there, and there is no building.</summary>
        public bool IsFree(int x, int y) => Passage((x, y)) == 0 && _city.BuildingAt(x, y) == 0;

        /// <summary>Zero where an army walks, and what it takes to tear down what is there: 1 for a building, 3 a wall and 4 a tower or a gatehouse. Null if it cannot pass.</summary>
        private int? Passage((int X, int Y) at)
        {
            if (!scene.Map.Contains(at.X, at.Y)) return null;
            var terrain = scene.Map.TerrainAt(at.X, at.Y);
            if ((terrain & Terrain.Unmapped) != 0) return null;
            if ((terrain & Terrain.Gate) != 0) return 4;
            if (scene.Map.IsFerryLane(at.X, at.Y)) return null;
            if ((terrain & Terrain.Road) != 0) return 0;
            if ((terrain & Terrain.Wall) != 0) return 3;
            if ((terrain & Terrain.Building) != 0)
            {
                int id   = _city.BuildingAt(at.X, at.Y);
                int type = id == 0 ? 0 : _city.Building(id).Type;
                return type switch
                {
                    Forts.Ground or Forts.Fort => 0,
                    _ when Lasting.Contains(type) => null,
                    _                          => 1,
                };
            }
            return (terrain & (Terrain.Rock | Terrain.Water)) != 0 ? null : 0;
        }

        private static Building? Tearable(Building building) =>
            !building.InUse || Lasting.Contains(building.Type) || building.Type is Forts.Fort or Forts.Ground ? null : building;

        /// <summary>
        /// The way there, through the buildings only if going around them takes much longer, and around the cells where their own
        /// fight. If there is none, through everything.
        /// </summary>
        private byte[]? WayTo((int X, int Y) from, (int X, int Y) to)
        {
            var fights = combat.CellsOfFights(ofThoseWhoAttack: true);
            return Paths.FindCheapest(scene.Map, from, to, CostOf) ?? (fights.Contains(to) ? null : Paths.Find(scene.Map, from, to, (x, y) => Passage((x, y)) != null));

            int? CostOf(int x, int y) => fights.Contains((x, y)) || IsFort((x, y)) ? null : Passage((x, y)) switch
            {
                null => null,
                1    => 1 + CostOfBuilding,
                3    => 1 + CostOfWall,
                _    => 1,
            };
        }

        private bool IsFort((int X, int Y) at) => _city.BuildingAt(at.X, at.Y) is not 0 and var id && _city.Building(id).Type is Forts.Ground or Forts.Fort;

        // ---- Companies

        /// <summary>Each company decides what to do, a few times a day.</summary>
        public void Update()
        {
            var people = _city.Figures().Where(f => Fighters.IsEnemy(f.Type) && f.Action != Combat.Dying).ToLookup(f => f.Company);
            foreach (var each in Armies.ToArray())
            {
                var company = each;
                company.Dismiss();
                foreach (var soldier in people[company.Id]) company.Enlist(soldier, combat.ModelOf(soldier).Strength);
                if (company.Count == 0) company.Delete();
                else if (_city.Figure(company.FirstSoldier) is { IsHidden: false } first) company.Post = first.At;
            }

            foreach (var invasion in Armies.GroupBy(company => company.Invasion).ToArray()) Lead(invasion.OrderBy(company => company.Wave).ToArray());
            if (AreHere) return;
            _hits.Clear();
            _reckless.Clear();
        }

        private void Lead(Company[] companies)
        {
            var leader = companies[0];
            var troops = _city.OwnCompanies().Where(company => company.Count > 0).ToArray();
            if (companies.Sum(company => company.Count) > Reckless * troops.Sum(company => company.SoldierType == Army.Charioteer ? company.Count + company.Count / 2 : company.Count)) _reckless.Add(leader.Invasion);
            bool isReckless = _reckless.Contains(leader.Invasion), isFar = !troops.Any(company => Combat.Distance(company.Post, leader.Post) <= Far);
            var threat = isReckless ? null : troops.OrderBy(company => Combat.Distance(company.Post, leader.Post)).ThenByDescending(company => company.Count)
                .Where(company => Combat.Distance(company.Post, leader.Post) <= Near).Select(company => (Company?)company).FirstOrDefault();

            Building? target = null;
            if (threat == null)
            {
                target = Keep(leader) ?? Choose(leader);
                leader.Lost = target == null ? leader.Lost + 1 : 0;
            }

            foreach (var each in companies)
            {
                var company = each;
                company.Age++;
                company.FightHalt    = Math.Max(0, company.FightHalt - 1);
                company.MissileHalt  = Math.Max(0, company.MissileHalt - 1);
                company.MissileAlert = Math.Max(0, company.MissileAlert - 1);
                if (leader.Lost >= MostLost) company.IsFleeing = true;
                if (company.IsFleeing) continue;

                company.TargetBuilding = target?.Id ?? 0;
                bool isShot = company.MissileHalt == 0 && company.MissileAlert > 0;
                var next    = company.MissileHalt > 0 ? Phase.Stand : isShot || isReckless && company.Age >= CommandsToGather ? Phase.March : NextPhase(company, isFar || isReckless);
                if (next == Phase.Stand) company.Goal = company.Post;
                else if (isShot && company.ShotBy > 0 && _city.Company(company.ShotBy) is { InUse: true } shooters) company.Goal = shooters.Post;
                else if (next == Phase.Gather) company.Goal = RoomFor(company, Beside(leader.Post, company)) ?? company.Post;
                else if (threat is { } soldiers) company.Goal = Beside(soldiers.Post, company);
                else if (target is { } building) company.Goal = company.Wave == 0 ? (building.X, building.Y) : Beside((building.X, building.Y), company);
                else company.Goal = company.Post;
            }
        }

        private enum Phase { Gather, March, Stand }

        /// <summary>
        /// For its first month in the city a company gathers with the others where they came in, and does nothing else unless it is
        /// attacked. After that it marches for a while, stands, and gets together with the others again.
        /// </summary>
        private static Phase NextPhase(Company company, bool isFar)
        {
            if (company.Age < CommandsToGather)
            {
                company.March = FirstMarch;
                return Phase.Gather;
            }
            var (march, halt, gathering) = company.Formation == Formation.Horde
                ? company.Wave switch { < 2 => (4, 2, 2), < 4 => (5, 3, 2), _ => (6, 4, 2) }
                : isFar ? (12, 1, 1) : (4, 2, 6);
            if (company.Formation == Formation.Horde && isFar) (march, halt, gathering) = (march + 6, halt - 1, 1);

            if (company.Halt > 0)
            {
                (company.March, company.Gathering) = (0, 0);
                if (--company.Halt <= 0) company.Gathering = gathering;
                return Phase.Stand;
            }
            if (company.Gathering > 0)
            {
                company.March = 0;
                if (--company.Gathering > 0) return Phase.Gather;
                company.March = march;
                return Phase.March;
            }
            if (--company.March > 0) return Phase.March;
            company.Halt = halt;
            return Phase.Stand;
        }

        /// <summary>The closest place where the whole company fits, without buildings or people of other companies.</summary>
        private (int X, int Y)? RoomFor(Company company, (int X, int Y) at)
        {
            int id     = company.Id;
            var places = Enumerable.Range(0, Math.Max(1, company.Count)).Select(i => Formations.PlaceOf(company.Formation, company.SoldierType, i)).Distinct().ToArray();
            var taken  = _city.Figures().Where(figure => figure.Company != id && !figure.IsHidden && (Fighters.IsEnemy(figure.Type) || Army.IsSoldier(figure.Type))).Select(figure => figure.At).ToHashSet();
            var ways   = Paths.DistancesFrom(scene.Map, company.Post, (x, y) => Passage((x, y)) == 0);
            return ClosestTo(at, cell => places.All(place => (X: cell.X + place.X, Y: cell.Y + place.Y) is var spot && IsFree(spot.X, spot.Y) && ways[spot.X, spot.Y] > 0 && !taken.Contains(spot)), RoomReach);
        }

        private (int X, int Y) Beside((int X, int Y) at, Company company)
        {
            int side   = company.Side / 2 % 4;
            var places = (company.Formation == Formation.Horde ? HordeWaves : LineWaves)[side / 2];
            var place  = places[company.Wave % places.Length];
            if (side % 2 != 0) place = (place.Y, place.X);
            return ClosestTo((at.X + place.X, at.Y + place.Y), cell => Passage(cell) == 0) ?? at;
        }

        private static (int X, int Y)? ClosestTo((int X, int Y) at, Func<(int X, int Y), bool> suits, int most = SpotReach)
        {
            for (int reach = 0; reach <= most; reach++)
                for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) == reach && suits((at.X + x, at.Y + y))) return (at.X + x, at.Y + y);
            return null;
        }

        /// <summary>What it goes for already, if it is still there.</summary>
        private Building? Keep(Company leader) =>
            leader.TargetBuilding > 0 && _city.Building(leader.TargetBuilding) is { InUse: true } building && Tearable(building) != null ? building : null;

        private Building? Choose(Company leader)
        {
            var reached = Paths.DistancesFrom(scene.Map, leader.Post, (x, y) => Passage((x, y)) != null);
            var options = _city.Buildings().Where(b => Tearable(b) != null && reached[b.X, b.Y] > 0).ToLookup(b => b.Type);
            foreach (int type in Targets[Math.Clamp(leader.AttackKind, 0, Targets.Length - 1)].Concat(AnyTarget))
                if (options[type].OrderBy(b => Combat.Distance((b.X, b.Y), leader.Post)).Select(b => (Building?)b).FirstOrDefault() is { } found) return found;
            return null;
        }

        // ---- People

        public void Move(Figure figure)
        {
            var company = _city.Company(figure.Company);
            if (!company.InUse)
            {
                _city.DeleteFigure(figure);
                return;
            }
            if (figure.IsHidden)
            {
                if (--figure.Wait > 0) return;
                figure.IsHidden = false;
            }
            if (company.IsFleeing && figure.Action != Fleeing && Walking.IsAtCrossing(figure))
            {
                figure.Action = Fleeing;
                _city.ClearRoute(figure);
                if (!Head(figure, _city.Scenario.Exit) && !Head(figure, company.Home))
                {
                    _city.DeleteFigure(figure);
                    return;
                }
            }

            bool isAtCrossing = Walking.IsAtCrossing(figure);
            if (figure.Action != Fleeing && isAtCrossing)
            {
                if (combat.Shoot(figure, FigureSide.Soldier))
                {
                    if (Fighters.HasChariot(figure.Type)) Army.ShowChariot(figure, figure.Facing, 0);
                    return;
                }
                Decide(figure, company);
                if (Combat.IsFighting(figure)) return;
            }

            int pace = combat.ModelOf(figure).Pace, step = _city.CurrentStep;
            bool moves = false;
            for (int i = step * pace / UsualPace; i < (step + 1) * pace / UsualPace && figure.Action != Forming; i++)
            {
                if (Tear(figure)) return;
                if (walking.Walk(figure))
                {
                    moves = true;
                    continue;
                }
                if (figure.Action == Fleeing)
                {
                    _city.DeleteFigure(figure);
                    return;
                }
                Rest(figure);
            }
            Show(figure, moves);
        }

        private static void Rest(Figure figure)
        {
            figure.Action = Forming;
            figure.Wait   = StepsToTryAgain;
            figure.Stand();
        }

        /// <summary>In the middle of a cell, someone may find a new place to go.</summary>
        private void Decide(Figure figure, Company company)
        {
            if (figure.Wait > 0)
            {
                figure.Wait--;
                return;
            }
            // In a fight soldiers come first, and each one goes after a different one.
            if (company.FightHalt > 0)
            {
                var known = combat.QuarryOf(figure);
                if ((known ?? combat.Choose(figure, FigureSide.Soldier, isChasedLast: true, _ => true)) is { } soldier)
                {
                    if (known != null && figure.Action == Chasing && figure.RouteStep < figure.RouteLength) return;
                    if (soldier.At == figure.At) combat.Meet(figure);
                    if (Combat.IsFighting(figure)) return;
                    if (soldier.At != figure.At && Head(figure, soldier.At)) figure.Action = Chasing;
                    else
                    {
                        figure.StopChasing();
                        Rest(figure);
                    }
                    return;
                }
            }
            figure.StopChasing();

            var place = Formations.PlaceOf(company.Formation, company.SoldierType, figure.PlaceInCompany);
            var spot  = (X: company.Goal.X + place.X, Y: company.Goal.Y + place.Y);
            bool isAttacking = company.TargetBuilding > 0 && company.Goal != company.Post;
            spot = ClosestTo(spot, cell => isAttacking ? Passage(cell) != null : Passage(cell) == 0) ?? company.Goal;
            if (figure.Action == Marching && figure.Destination == spot && figure.RouteStep < figure.RouteLength && ++figure.RoamLength < StepsToLookAgain) return;
            figure.RoamLength = 0;
            if (figure.At == spot)
            {
                Rest(figure);
                return;
            }
            if (Head(figure, spot) || spot != company.Goal && figure.At != company.Goal && Head(figure, company.Goal)) figure.Action = Marching;
            else Rest(figure);
        }

        private bool Head(Figure figure, (int X, int Y) to) =>
            scene.Map.Contains(to.X, to.Y) && WayTo(figure.At, to) is { } way && walking.Follow(figure, to, way);

        /// <summary>Hits what is in the way until it falls. False if nothing is.</summary>
        private bool Tear(Figure figure)
        {
            if (walking.NextCell(figure) is not { } next || Passage(next.At) is not (> 0 and var kind)) return false;
            figure.Ram(next.Side);
            if (++figure.CellsRoamed % StepsPerHit != 0) return true;
            int hits = _hits.GetValueOrDefault(next.At) + 1;
            _hits[next.At] = hits;
            figure.FightFrame = (byte)(hits % (HitsToTear + 2));
            if (Fighters.FightOf(figure.Type, _city.Scenario.Enemy) is { } fight) figure.Image = fight + next.Side + Paths.Directions.Length * (figure.FightFrame / 2);
            figure.FightFrame = 0;
            if (hits <= kind switch { 4 => HitsForTower, 3 => HitsForWall, _ => HitsToTear }) return true;
            _hits.Remove(next.At);
            if (_city.BuildingAt(next.At.X, next.At.Y) is not 0 and var id) Fell(WholeOf(_city.Building(id), next.At));
            else fires.Ruin(next.At);
            return true;
        }

        private void Fell(Building building)
        {
            Razing?.Invoke(building);
            fires.Raze(building);
        }

        /// <summary>The spaces of a storage yard fall with it.</summary>
        private Building WholeOf(Building building, (int X, int Y) at) => building.Type != BuildingCatalog.StorageSpace ? building
            : _city.Buildings().First(b => b.Type == BuildingCatalog.StorageYard && CityScene.SquareFrom(b).Contains(at));

        private void Show(Figure figure, bool isMoving)
        {
            if (Fighters.WalkOf(figure.Type, _city.Scenario.Enemy) is not { } walk) return;
            if (isMoving) Walking.Animate(figure, walk);
            else
            {
                figure.Frame = 0;
                figure.Image = walk + figure.Facing;
            }
            if (Fighters.HasChariot(figure.Type)) Army.ShowChariot(figure, figure.Facing, figure.Frame);
        }
    }
}
