using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The forts and their companies: the recruiter trains the soldiers, one by one, and they go to live in the forts.</summary>
    internal class Army(CityScene scene, Walking walking, Combat combat)
    {
        public const int Archer = FigureType.Archer, Infantryman = FigureType.Infantryman, Charioteer = FigureType.Charioteer, Standard = FigureType.Standard;

        // At rest and, on the way to the fort, back from somewhere else, as a recruit, and to and from the academy.
        private const FigureAction Resting = (FigureAction)8, Returning = (FigureAction)9, ToAcademy = (FigureAction)13,
            ToFort = (FigureAction)22, FromAcademy = (FigureAction)23, ToStandard = (FigureAction)11, AtStandard = (FigureAction)12,
            Leaving = (FigureAction)15, ComingBack = (FigureAction)16, Away = (FigureAction)17;

        private const int NearbyReach = 6, FarReach = 20, StepsToTryAgain = 10;
        private const int StepsToRest = 2000, FirstFastCell = 6, LastFastCell = 19; // of a charge
        private const int Frightened = 20, MoraleChange = 5, MonthsAway = 3, HealedPerDay = 2;

        private const int ExperienceOfSeth = 10, AcademyExperience = 25, MostExperience = 100;
        private const int WeaponsPerSoldier = 100;
        private const int Names = Forts.Most + 2; // two kinds may still wait for their fort, with their names

        // Lines of the warnings.
        private const int NeedsRecruiter = 40, NeedsWeapons = 41, TooFrightened = 51, NoWay = 211;

        // Of the standard: the pole, lower with less morale; the badge of experience; the flag, for each type; and the emblem.
        private const int PoleImage = 13294, BadgeImage = 13427, FlagImage = 13267, EmblemImage = 13315, StandardProgress = 15;
        private const int StandardStates = 20, PerState = 5, StandardFrames = 16, FlagImages = 9, StillFlag = 8;
        private const int ChariotImage = 6459, ImagesPerStep = 8;
        // Of the chariot from its driver, one for each direction, as in the original.
        internal static readonly (sbyte X, sbyte Y)[] ChariotOffsets = [(22, -18), (27, -3), (23, 17), (0, 11), (-21, 17), (-25, -1), (-23, -17), (0, -12)];


        private readonly SavedCity _city = scene.City;

        /// <summary>Sends someone to a tower, which comes before the companies. False if there is no need.</summary>
        public Func<Building, bool>? Guard { private get; set; }

        /// <summary>The line of a warning about a new fort.</summary>
        public event Action<int>? Warned;

        public static bool IsSoldier(int type) => FigureType.IsSoldier(type);

        private static int ImageOf(int type) => type switch { Archer => 4483, Infantryman => 4683, _ => 4851 };
        private const int UsualPace = 12;
        private int PaceOf(int type) => combat.ModelOf(type).Pace;
        private static Recruit RecruitFor(int type) => type switch { Archer => Recruit.Archer, Infantryman => Recruit.Infantryman, _ => Recruit.Charioteer };

        public bool HasAllForts => _city.OwnCompanies().Count() >= Forts.Most;

        /// <summary>The soldiers of the fort that starts in the cell, with their company, which still has nobody.</summary>
        public void Build(BuildingKind kind, int x, int y)
        {
            int type = kind.Type switch { Forts.Archers => Archer, Forts.Charioteers => Charioteer, _ => Infantryman };
            var home = (X: x + Forts.ToGround.X, Y: y + Forts.ToGround.Y);
            if (_city.NewCompany() is not { } company || _city.BuildingStore.New(2) is not { Length: 2 } parts) return;
            var (fort, ground) = (parts[0], parts[1]);
            Place(fort, Forts.Fort, (x, y), Forts.Size);
            Place(ground, Forts.Ground, home, Forts.GroundSize);
            (fort.Soldiers, fort.Next, fort.Sector) = (type, ground.Id, Sector.Military);
            (ground.Previous, ground.Sector)        = (fort.Id, Sector.None);

            var veterans = _city.Veterans[type];
            var names    = _city.OwnCompanies().Select(each => each.Name).Concat(_city.Veterans.All.Select(each => each.Name)).ToHashSet();
            company.Create(veterans?.Name ?? Enumerable.Range(0, Names).First(name => !names.Contains(name)), type, fort.Id, home);
            fort.Company = ground.Company = company.Id;
            if (walking.Appear(Standard, home, default) is { } standard)
            {
                company.Standard   = standard.Id;
                (standard.Building, standard.Company) = (fort.Id, company.Id);
                standard.Progress  = StandardProgress;
                standard.Fine      = (home.X * Figure.CellLength + Figure.CellLength / 2, home.Y * Figure.CellLength + Figure.CellLength / 2);
                Wave(standard);
            }
            _city.CountCompanies();
            if (veterans is { } old) Rejoin(company, old);

            var recruiters = _city.Buildings().Where(b => b is { Type: BuildingCatalog.Recruiter, Workers: > 0 }).ToArray();
            if (recruiters.Length == 0) Warned?.Invoke(NeedsRecruiter);
            else if (type == Infantryman && recruiters.All(b => b.Goods < WeaponsPerSoldier)) Warned?.Invoke(NeedsWeapons);

            void Place(Building part, int partType, (int X, int Y) at, int size)
            {
                part.Create(partType, at.X, at.Y, size, scene.Map);
                foreach (var cell in part.Cells()) _city.BuildingStore.SetAt(cell.X, cell.Y, part.Id);
            }
        }

        /// <summary>The soldiers of the mission before come into the map and go to their new fort.</summary>
        private void Rejoin(Company company, Veterans veterans)
        {
            var from = Paths.Find(scene.Map, _city.Scenario.Entry, company.Home) != null ? _city.Scenario.Entry : _city.Scenario.Exit;
            for (int i = 0; i < veterans.Count; i++)
                if (walking.Appear(veterans.Soldier, from, ComingBack) is { } soldier) (soldier.Company, soldier.IsAtRest) = (company.Id, true);
            Recount();
            company.Experience = veterans.Experience;
            _city.Veterans.Remove(veterans.Soldier);
        }

        /// <summary>Another day: each company with room for it asks for a soldier, and the recruiters send those that are ready.</summary>
        public void Update()
        {
            Recount();
            foreach (var each in _city.OwnCompanies())
            {
                var company = each;
                company.Wanted = company is { IsHome: true, IsCursed: false, Count: < Company.Most } ? RecruitFor(company.SoldierType) : Recruit.None;
                if (company.IsHome)
                    foreach (var soldier in Soldiers(company).Where(soldier => soldier.Action == Resting).ToArray()) Heal(soldier);
            }
        }

        /// <summary>Twice a day: which companies stand in formation, which way they face, and who runs back to the fort.</summary>
        public void Command()
        {
            Recount();
            foreach (var each in _city.OwnCompanies().Where(company => company.Count > 0).ToArray())
            {
                var company = each;
                company.FightHalt    = Math.Max(0, company.FightHalt - 1);
                company.MissileHalt  = Math.Max(0, company.MissileHalt - 1);
                company.MissileAlert = Math.Max(0, company.MissileAlert - 1);
                combat.Turn(company, _city.Figure(company.FirstSoldier).At);
                if (company is { IsFleeing: true, IsHome: false, IsAway: false } && company.Post != company.Home)
                {
                    Place(company, company.Home);
                    Order(company, Returning, isAtRest: true);
                }
            }
        }

        private IEnumerable<Figure> Soldiers(Company company)
        {
            int id = company.Id;
            return _city.Figures().Where(f => IsSoldier(f.Type) && f.Company == id);
        }

        private static void Heal(Figure soldier) => soldier.Damage = (byte)Math.Max(0, soldier.Damage - HealedPerDay);

        /// <summary>Finds out who is in each company. Those behind take the places of the fallen.</summary>
        private void Recount()
        {
            var companies = _city.OwnCompanies().ToDictionary(company => company.Id);
            if (companies.Count == 0) return;
            foreach (var company in companies.Values) company.Dismiss();
            foreach (var soldier in _city.Figures().Where(f => IsSoldier(f.Type) && f.Action != Combat.Dying))
                if (companies.TryGetValue(soldier.Company, out var company)) company.Enlist(soldier, combat.ModelOf(soldier).Strength);
            foreach (var each in companies.Values)
            {
                var company = each;
                company.IsStill = company.Count > 0 && Soldiers(company).All(soldier => soldier.IsStanding || soldier.Action == Combat.Dying);
            }
        }

        /// <summary>The recruiter sends a soldier every few days, depending on its workers.</summary>
        public void Train(Building recruiter)
        {
            if (recruiter.Type != BuildingCatalog.Recruiter || DaysToTrain(recruiter.Workers * 100 / Math.Max(1, scene.Models[recruiter.Type].Employees)) is not { } days) return;
            if (++recruiter.DaysOfTraining <= days) return;
            recruiter.DaysOfTraining = 0;

            if (Guard?.Invoke(recruiter) == true) return;
            var waiting = _city.OwnCompanies().Where(c => CanArm(recruiter, c.Wanted)).ToArray();
            if (waiting.Length == 0) return;
            var next = waiting.OrderByDescending(c => c.Wanted).ThenBy(c => Distance(_city.Building(c.Fort), recruiter)).First();
            if (walking.Appear(next.SoldierType, recruiter.Road, ToFort) is not { } soldier) return;
            (soldier.Company, soldier.IsAtRest, soldier.Direction) = (next.Id, true, 4);
            if (next.Wanted == Recruit.Infantryman) recruiter.Goods -= WeaponsPerSoldier;
            if (next.Wanted == Recruit.Charioteer) recruiter.OtherGoods -= WeaponsPerSoldier;
            bool isTaught = ClosestAcademy(_city.Building(next.Fort)) is { } academy && walking.Head(soldier, academy.Road);
            if (isTaught) soldier.Action = ToAcademy;
            Recount();
            next.Experience = Share(next.Experience, next.Count, (isTaught ? AcademyExperience : 0) + (TempleComplexes.IsOf(_city, Gods.Seth) ? ExperienceOfSeth : 0));
            Show(soldier, isMoving: false);
        }

        /// <summary>What the company knows once a new soldier brings what they learned.</summary>
        private static int Share(int experience, int soldiers, int learned)
        {
            var (sum, parts) = experience < AcademyExperience && learned == AcademyExperience
                ? ((soldiers - 1) * experience + learned, soldiers)
                : ((2 * soldiers - 1) * experience + learned, 2 * soldiers);
            return Math.Min(MostExperience, (sum + parts - 1) / Math.Max(1, parts));
        }

        /// <summary>One with all its teachers.</summary>
        private Building? ClosestAcademy(Building fort) =>
            _city.Buildings().Where(b => b.Type == BuildingCatalog.Academy && b.HasRoad && b.Workers >= scene.Models[BuildingCatalog.Academy].Employees)
                .OrderBy(b => Distance(b, fort)).FirstOrNull();

        private static int Distance(Building one, Building other) => Math.Max(Math.Abs(one.X - other.X), Math.Abs(one.Y - other.Y));

        private static bool CanArm(Building recruiter, Recruit wanted) => wanted switch
        {
            Recruit.Archer      => true, // they bring their own bows
            Recruit.Infantryman => recruiter.Goods >= WeaponsPerSoldier,
            Recruit.Charioteer  => recruiter.OtherGoods >= WeaponsPerSoldier,
            _                   => false,
        };

        private static int? DaysToTrain(int staff) => staff switch { >= 100 => 8, >= 75 => 12, >= 50 => 16, >= 25 => 32, >= 1 => 48, _ => null };

        public void Move(Figure soldier)
        {
            var company = _city.Company(soldier.Company);
            if (!company.IsOurs)
            {
                _city.FigureStore.Delete(soldier);
                return;
            }
            if (company.IsWinded && company.Rest++ > StepsToRest) company.IsWinded = false; // each soldier counts
            if (soldier.Action == Figure.Aboard)
            {
                if (company.Ship == 0) _city.FigureStore.Delete(soldier);
                return;
            }
            if (soldier.Action is ToStandard or AtStandard)
            {
                MoveInField(soldier, company);
                return;
            }
            if (soldier.Action == Leaving) Leave(soldier);
            if (soldier.Action is not (Resting or Returning or ComingBack or ToAcademy or ToFort or FromAcademy)) return;

            var place  = Formations.AtRest[soldier.PlaceInCompany % Formations.AtRest.Length];
            var spot   = (company.Home.X + place.X, company.Home.Y + place.Y);
            int pace   = PaceOf(soldier.Type), step = _city.CurrentStep;
            bool moves = false;
            for (int i = step * pace / UsualPace; i < (step + 1) * pace / UsualPace; i++)
            {
                if (soldier.Action != Resting && walking.Walk(soldier))
                {
                    moves = true;
                    continue;
                }
                if (soldier.Action == ToAcademy) (soldier.Action, company.IsTaught) = (FromAcademy, true);
                else if (soldier.At == spot)
                {
                    _city.FigureStore.ClearRoute(soldier);
                    soldier.Action = Resting;
                    soldier.Stand();
                    break;
                }
                else if (soldier.Action == Resting) soldier.Action = Returning;
                if (walking.Head(soldier, spot)) continue;
                _city.FigureStore.Delete(soldier); // the fort is cut off
                return;
            }
            if (moves || soldier.Action == Resting) Show(soldier, moves);
        }

        // ---- In the field

        /// <summary>
        /// Someone who was sent out goes to their place beside the standard, and stands there. Some orders have them go
        /// after whoever comes close.
        /// </summary>
        private void MoveInField(Figure soldier, Company company)
        {
            if (soldier.Action == ToStandard && !Walking.IsAtCrossing(soldier))
            {
                Show(soldier, Advance(soldier, isCharging: IsCharging(company)));
                return;
            }

            var place = Formations.PlaceOf(company.Formation, soldier.Type, soldier.PlaceInCompany);
            var spot  = ClosestFree((company.Goal.X + place.X, company.Goal.Y + place.Y), company.Goal);
            int reach = company.Formation switch 
            {
                Formation.MopUp  => FarReach,
                Formation.Nearby => NearbyReach,
                Formation.Charge when !IsCharging(company) => NearbyReach,
                _ => 0,
            };
            // Whoever is on the way to the standard gets there first. Then each one goes after a different enemy.
            bool isNew = false;
            Figure? foe = null;
            if (reach > 0 && (soldier.Action == AtStandard || soldier.Quarry != 0))
            {
                bool Suits(Figure enemy) => Combat.Distance(enemy.At, soldier.At) <= reach && (reach == FarReach || Combat.Distance(enemy.At, spot) <= reach);
                foe = combat.QuarryOf(soldier) is { } quarry && (reach == FarReach || Suits(quarry)) ? quarry : null;
                if (foe == null) (foe, isNew) = (combat.Choose(soldier, FigureSide.Enemy, isChasedLast: false, Suits), true);
            }
            if (foe == null) soldier.StopChasing();
            // Those who shoot stay, unless the enemy is too far.
            bool isWithinReach = foe is { } near && combat.ModelOf(soldier) is { MissileAttack: > 0 } model && Combat.Distance(near.At, soldier.At) <= model.Range;
            if ((isWithinReach || soldier.At == spot || soldier.FightFrame > 0) && combat.Shoot(soldier, FigureSide.Enemy))
            {
                if (soldier.Type == Charioteer) ShowChariot(soldier, soldier.Facing, 0);
                return;
            }
            var to = foe is { } enemy && !isWithinReach ? enemy.At : foe is { } aim ? RoomToShoot(soldier, aim) : spot;
            if (soldier.At == to)
            {
                if (foe != null) combat.Meet(soldier); // when they are in the same cell
                if (Combat.IsFighting(soldier)) return;
                if (IsCharging(company)) company.Formation = Formation.Nearby; // the first who arrives ends the charge
                soldier.Action = AtStandard;
                soldier.Stand();
                Show(soldier, isMoving: false);
                return;
            }
            if (soldier.Wait > 0)
            {
                soldier.Wait--;
                return;
            }
            // They go to where the enemy was, and only then look for them again.
            bool isOnTheWay = soldier.Action == ToStandard && soldier.RouteStep < soldier.RouteLength && (foe != null && !isWithinReach ? !isNew : soldier.Destination == to);
            if (!isOnTheWay && !HeadAroundFights(soldier, to))
            {
                soldier.StopChasing();
                (soldier.Action, soldier.Wait) = (AtStandard, StepsToTryAgain);
                soldier.Stand();
                Show(soldier, isMoving: false);
                return;
            }
            soldier.Action = ToStandard;
            Show(soldier, Advance(soldier, isCharging: IsCharging(company)));
        }

        /// <summary>Where it is, unless another one stands there already: then the closest cell from where it still reaches the enemy.</summary>
        private (int X, int Y) RoomToShoot(Figure soldier, Figure enemy)
        {
            const int most = 3;
            if (!IsTaken(soldier.At)) return soldier.At;
            int range = combat.ModelOf(soldier).Range;
            for (int reach = 1; reach <= most; reach++)
                foreach (var (x, y) in Paths.Around(soldier.At.X - reach + 1, soldier.At.Y - reach + 1, 2 * reach - 1))
                    if (Combat.Distance((x, y), enemy.At) <= range && Paths.CanWalk(scene.Map, x, y) && !IsTaken((x, y))) return (x, y);
            return soldier.At;

            bool IsTaken((int X, int Y) at) => _city.FiguresAt(at.X, at.Y).Any(other => other.Id != soldier.Id && IsSoldier(other.Type) && other.Action is AtStandard or Combat.Fighting);
        }

        private bool HeadAroundFights(Figure soldier, (int X, int Y) to)
        {
            var fights = combat.CellsOfFights(ofThoseWhoAttack: false);
            return walking.Head(soldier, to, (x, y) => Paths.CanWalk(scene.Map, x, y, by: FigureType.CrossingOf(soldier.Type)) && !fights.Contains((x, y)));
        }

        private static bool IsCharging(Company company) => company is { Formation: Formation.Charge, IsWinded: true, SoldierType: Charioteer };

        /// <summary>Walks at its own pace, or twice as fast in the middle of a charge. False if it did not move.</summary>
        private bool Advance(Figure soldier, bool isCharging = false)
        {
            int pace   = PaceOf(soldier.Type) * (isCharging && soldier.RouteStep is >= FirstFastCell and <= LastFastCell ? 2 : 1), step = _city.CurrentStep;
            bool moves = false;
            for (int i = step * pace / UsualPace; i < (step + 1) * pace / UsualPace; i++) moves |= walking.Walk(soldier);
            return moves || !Walking.IsAtCrossing(soldier);
        }

        private (int X, int Y) ClosestFree((int X, int Y) spot, (int X, int Y) otherwise)
        {
            for (int reach = 0; reach <= Company.Most / 4; reach++)
                for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                        if (Math.Max(Math.Abs(x), Math.Abs(y)) == reach && Paths.CanWalk(scene.Map, spot.X + x, spot.Y + y)) return (spot.X + x, spot.Y + y);
            return otherwise;
        }

        /// <summary>The company of a fort, its ground, a soldier or a standard that is in the cell, or null.</summary>
        public int? CompanyAt(int x, int y)
        {
            foreach (var figure in _city.FiguresAt(x, y).Where(figure => !figure.IsHidden))
                if ((IsSoldier(figure.Type) || figure.Type == Standard) && _city.Company(figure.Company) is { IsOurs: true, Ship: 0 }) return figure.Company;
            var building = _city.Building(_city.BuildingAt(x, y));
            return building.InUse && building.Type is Forts.Fort or Forts.Ground && _city.Company(building.Company).IsOurs ? building.Company : null;
        }

        /// <summary>Sends a company to a cell. False if it does not obey, which is told with a warning.</summary>
        public bool Send(int number, int x, int y)
        {
            var company = _city.Company(number);
            if (company.IsOurs && IsFortOf(company, x, y)) return Recall(number);
            if (company is { IsOurs: true, Ship: > 0 }) return Unload?.Invoke(_city.Figure(company.Ship), (x, y)) == true;
            if (!company.IsOurs || company.IsCursed || company.IsAway || company.Count == 0 || company.Post == (x, y)) return false;
            if (!Paths.CanWalk(scene.Map, x, y) || Paths.Find(scene.Map, company.Post, (x, y)) == null) return Refuse(NoWay);
            if (company.Morale <= Frightened || company.IsFleeing) return Refuse(TooFrightened);
            if (company is { Formation: Formation.Charge, SoldierType: Charioteer })
            {
                if (!company.IsWinded) company.IsWinded = true;
                else if (company.Post == company.Home) company.Formation = Formation.Nearby; // they came back in the middle of a charge
            }
            company.IsHome = company.IsStill = false;
            Place(company, (x, y));
            Order(company, ToStandard, isAtRest: false);
            return true;
        }

        /// <summary>The company goes back to its fort. False if there is no way.</summary>
        public bool Recall(int number)
        {
            var company = _city.Company(number);
            if (company is { IsOurs: true, Ship: > 0 }) return Unload?.Invoke(_city.Figure(company.Ship), company.Home) == true;
            if (!company.IsOurs || company.IsAway || company.Post == company.Home) return false;
            if (Paths.Find(scene.Map, company.Post, company.Home) == null) return Refuse(NoWay);
            _left[number] = (company.Fort, company.Post);
            Place(company, company.Home);
            Order(company, Returning, isAtRest: true);
            return true;
        }

        private readonly Dictionary<int, (int Fort, (int X, int Y) Post)> _left = new(); // where each company was before it was called back

        private bool IsFortOf(Company company, int x, int y) =>
            _city.Building(_city.BuildingAt(x, y)) is { InUse: true, Type: Forts.Fort or Forts.Ground } building && building.Company == company.Id;

        /// <summary>The company is in its fort, and was called back there from some other place.</summary>
        public bool CanGoBack(int number) => _city.Company(number) is { IsOurs: true, IsCursed: false, IsAway: false, Ship: 0, Count: > 0 } company
            && company.Post == company.Home && _left.TryGetValue(number, out var left) && left.Fort == company.Fort;

        /// <summary>Sends it again to where it was before it was called back.</summary>
        public bool GoBack(int number) => CanGoBack(number) && Send(number, _left[number].Post.X, _left[number].Post.Y);

        private bool Refuse(int warning)
        {
            Warned?.Invoke(warning);
            return false;
        }

        private void Order(Company company, FigureAction action, bool isAtRest)
        {
            int id = company.Id;
            foreach (var each in _city.Figures().Where(f => IsSoldier(f.Type) && f.Company == id && f.Action != Combat.Dying).ToArray())
            {
                var soldier = each;
                (soldier.IsAtRest, soldier.Wait, soldier.FightFrame) = (isAtRest, 0, soldier.Action == Combat.Fighting ? soldier.FightFrame : (byte)0);
                if (soldier.Action == Combat.Fighting) soldier.ActionBefore = action;
                else soldier.Action = action;
                soldier.StopChasing();
                // They turn back in the middle of the next cell.
                soldier.RouteLength = soldier.RouteStep;
            }
        }

        /// <summary>The standard goes ahead of the soldiers.</summary>
        private void Place(Company company, (int X, int Y) at)
        {
            company.Goal = company.Post = at;
            var standard = _city.Figure(company.Standard);
            if (!standard.InUse || standard.Type != Standard) return;
            standard.IsHidden = false;
            _city.FigureStore.Move(standard, at);
            standard.Fine = (at.X * Figure.CellLength + Figure.CellLength / 2, at.Y * Figure.CellLength + Figure.CellLength / 2);
        }

        public void SetFormation(int number, Formation formation)
        {
            var company = _city.Company(number);
            if (!company.IsOurs || formation == Formation.Charge && (company.SoldierType != Charioteer || company.IsWinded)) return;
            company.Formation = formation;
        }

        // ---- By ship

        /// <summary>Asks the ship that has a company aboard to leave it on land in a cell. False if it cannot.</summary>
        public Func<Figure, (int X, int Y), bool>? Unload;

        /// <summary>All its soldiers stand around the standard, close to the ship.</summary>
        public bool IsReadyToBoard(int number, (int X, int Y) ship, int reach)
        {
            var company = _city.Company(number);
            if (number == 0 || company is not { IsOurs: true, IsAway: false, Ship: 0 } || Combat.Distance(company.Post, ship) > reach) return false;
            var soldiers = Soldiers(company).Where(soldier => soldier.Action != Combat.Dying).ToArray();
            return soldiers.Length > 0 && soldiers.All(soldier => soldier.Action == Resting || soldier.Action == AtStandard && soldier.Wait == 0);
        }

        public void Board(int number, Figure ship)
        {
            var company = _city.Company(number);
            foreach (var each in Soldiers(company).Where(soldier => soldier.Action != Combat.Dying).ToArray())
            {
                var soldier = each;
                (soldier.ActionBefore, soldier.Action, soldier.Wait) = (soldier.Action, Figure.Aboard, 0);
                _city.FigureStore.ClearRoute(soldier);
                _city.FigureStore.Lift(soldier);
            }
            (company.Ship, company.IsHome) = (ship.Id, false);
            Place(company, ship.At);
        }

        /// <summary>The soldiers come out of the ship in a cell, and go on to another.</summary>
        public void Land(int number, (int X, int Y) at, (int X, int Y) to)
        {
            var company  = _city.Company(number);
            company.Ship = 0;
            Place(company, at);
            foreach (var each in Soldiers(company).Where(soldier => soldier.Action == Figure.Aboard).ToArray())
            {
                var soldier = each;
                (soldier.Action, soldier.Wait) = (AtStandard, 0);
                soldier.At       = at; // it was not on the map
                _city.FigureStore.Move(soldier, at);
                soldier.Previous = soldier.Destination = at;
                soldier.Progress = Figure.CellLength;
                soldier.Fine     = (at.X * Figure.CellLength, at.Y * Figure.CellLength);
                Show(soldier, isMoving: false);
            }
            if (to == company.Home) Recall(number);
            else Send(number, to.X, to.Y);
        }

        /// <summary>The ship sank with all of them.</summary>
        public void Drown(int number, Figure ship)
        {
            var company = _city.Company(number);
            if (!company.IsOurs || company.Ship != ship.Id) return;
            company.Ship = 0;
            foreach (var soldier in Soldiers(company).Where(soldier => soldier.Action == Figure.Aboard).ToArray()) _city.FigureStore.Delete(soldier);
            Place(company, company.Home);
            Recount();
        }

        // ---- In the service of the kingdom

        /// <summary>The companies chosen by the player go to a battle far away: those aboard a ship if it is by sea, or else the others. False if there are none.</summary>
        public bool Depart(int battle, bool isBySea)
        {
            var chosen = _city.OwnCompanies().Where(company => company is { IsChosen: true, IsAway: false, IsCursed: false, Count: > 0 } && company.Ship > 0 == isBySea).ToArray();
            foreach (var each in chosen)
            {
                var company = each;
                if (isBySea)
                {
                    company.Battle = battle; // the ship takes them
                    continue;
                }
                Place(company, company.Home); // the standard stays
                (company.Battle, company.Goal, company.IsHome) = (battle, _city.Scenario.Exit, false);
                Order(company, Leaving, isAtRest: false);
            }
            return chosen.Length > 0;
        }

        /// <summary>Walks out of the city, and is not seen until the battle is over.</summary>
        private void Leave(Figure soldier)
        {
            var exit = _city.Scenario.Exit;
            if (soldier.At != exit && (soldier.RouteStep < soldier.RouteLength || !Walking.IsAtCrossing(soldier) || walking.Head(soldier, exit)))
            {
                Show(soldier, Advance(soldier));
                return;
            }
            _city.FigureStore.ClearRoute(soldier);
            (soldier.Action, soldier.IsHidden) = (Away, true);
        }

        public int StrengthAt(int battle) => CompaniesAt(battle).Sum(company => company.Strength);

        private Company[] CompaniesAt(int battle) => _city.OwnCompanies().Where(company => company.Battle == battle).ToArray();

        /// <summary>Part of each company, in percent, dies far away.</summary>
        public void Lose(int battle, int percent)
        {
            foreach (var each in CompaniesAt(battle))
            {
                var company  = each;
                var soldiers = Soldiers(company).Where(soldier => soldier.Action != Combat.Dying).ToArray();
                int losses   = soldiers.Length * percent / 100;
                foreach (var soldier in soldiers.Take(losses)) _city.FigureStore.Delete(soldier);
                if (losses == soldiers.Length) (company.Battle, company.IsChosen, company.Goal) = (-1, false, company.Home);
            }
            Recount();
        }

        /// <summary>Those that are left come back to the city.</summary>
        public void Return(int battle)
        {
            foreach (var each in CompaniesAt(battle))
            {
                var company = each;
                (company.Battle, company.IsChosen, company.Goal) = (-1, false, company.Home);
                if (company.Ship > 0) continue; // they come by ship
                foreach (var member in Soldiers(company).ToArray())
                {
                    var soldier = member;
                    soldier.IsHidden = false;
                }
                Order(company, ComingBack, isAtRest: true);
            }
        }

        public void Choose(int number, bool isChosen)
        {
            var company = _city.Company(number);
            if (company is { IsOurs: true, IsAway: false }) company.IsChosen = isChosen;
        }

        /// <summary>Another month: those in the fort rest, and those away for too long miss it.</summary>
        public void TurnMonth()
        {
            foreach (var each in _city.OwnCompanies())
            {
                var company = each;
                company.Age = company.IsHome ? 0 : company.Age + 1;
                if (company.IsHome) (company.IsFleeing, company.Morale) = (false, company.Morale + MoraleChange);
                else if (company.Age > MonthsAway) company.Morale -= MoraleChange;
            }
        }

        /// <summary>The flag of the company moves, unless its soldiers rest.</summary>
        public void Wave(Figure standard)
        {
            var company = _city.Company(standard.Company);
            if (company.Ship > 0 && _city.Figure(company.Ship) is { InUse: true } ship)
            {
                if (standard.At != ship.At) _city.FigureStore.Move(standard, ship.At);
                standard.Fine = ship.Fine;
                standard.IsHidden = ship.IsHidden;
            }
            standard.Frame     = (byte)((standard.Frame + 1) % StandardFrames);
            standard.Image     = PoleOf(company);
            standard.CartImage = FlagOf(company, company.IsStill ? StillFlag : standard.Frame / 2);
        }

        private static int PoleOf(Company company) => PoleImage + StandardStates - company.Morale / PerState;
        private static int FlagOf(Company company, int frame) => FlagImage + frame + FlagImages * company.SoldierType switch { Infantryman => 0, Archer => 1, _ => 2 };

        public bool IsAboard(Figure standard) => _city.Company(standard.Company).Ship > 0;

        /// <summary>What to draw for the standard, from the ground up.</summary>
        public VisibleStandard? Look(Figure standard)
        {
            var company = _city.Company(standard.Company);
            return company.IsOurs ? Look(company, standard.Image, standard.CartImage) : null;
        }

        /// <summary>The standard of a company, even if it is not in the city because the company is in its fort.</summary>
        public VisibleStandard StandardOf(int number)
        {
            var company = _city.Company(number);
            return Look(company, PoleOf(company), FlagOf(company, 0));
        }

        private static VisibleStandard Look(Company company, int pole, int flag)
        {
            if (company.Ship > 0) return new VisibleStandard(Find(EmblemImage + company.Name), 0, 0, 0); // over the ship
            return new VisibleStandard(Find(pole), Find(BadgeImage + StandardStates - (company.Experience + 3) / PerState),
                Find(flag), Find(EmblemImage + company.Name));

            static int Find(int number) => GameImage.FromNumber(number)?.Index ?? 0;
        }

        private static void Show(Figure soldier, bool isMoving)
        {
            int first = ImageOf(soldier.Type);
            if (isMoving) Walking.Animate(soldier, first);
            else
            {
                soldier.Frame = 0;
                soldier.Image = first + soldier.Facing;
            }
            if (soldier.Type != Charioteer) return;
            ShowChariot(soldier, soldier.Facing, soldier.Frame);
        }

        public static void ShowChariot(Figure soldier, int side, int frame)
        {
            soldier.CartImage  = ChariotImage + side + ImagesPerStep * frame;
            soldier.CartOffset = ChariotOffsets[side];
        }
    }
}
