using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The forts and their companies: the recruiter trains the soldiers, one by one, and they go to live in the forts.</summary>
    internal class Army(CityScene scene, Walking walking)
    {
        public const int Archer = 11, Infantryman = 12, Charioteer = 13, Standard = 14;

        // At rest and, on the way to the fort, back from somewhere else, as a recruit, and to and from the academy.
        private const FigureAction Resting = (FigureAction)8, Returning = (FigureAction)9, ToAcademy = (FigureAction)13,
            ToFort = (FigureAction)22, FromAcademy = (FigureAction)23;

        private const int Academy = 94, AcademyExperience = 25, MostExperience = 100;
        private const int WeaponsPerSoldier = 100;

        // Lines of the warnings.
        private const int NeedsRecruiter = 40, NeedsWeapons = 41;

        // Of the standard: the pole, lower with less morale; the badge of experience; the flag, for each type; and the emblem.
        private const int PoleImage = 13294, BadgeImage = 13427, FlagImage = 13267, EmblemImage = 13315, StandardProgress = 15;
        private const int StandardStates = 20, PerState = 5, StandardFrames = 16, FlagImages = 9, StillFlag = 8;
        private const int ChariotImage = 6459, ImagesPerStep = 8;
        // Of the chariot from its driver, one for each direction, as in the original.
        private static readonly (sbyte X, sbyte Y)[] ChariotOffsets = [(22, -18), (27, -3), (23, 17), (0, 11), (-21, 17), (-25, -1), (-23, -17), (0, -12)];

        // The places in the ground, in the order soldiers take them.
        private static readonly (int X, int Y)[] Places =
            [(0, 0), (1, 0), (0, 1), (1, 1), (2, 0), (2, 1), (1, 2), (0, 2), (2, 2), (3, 0), (3, 1), (3, 2), (1, 3), (2, 3), (0, 3), (3, 3)];

        private readonly SavedCity _city = scene.City;

        /// <summary>The line of a warning about a new fort.</summary>
        public event Action<int>? Warned;

        public static bool IsSoldier(int type) => type is Archer or Infantryman or Charioteer;

        private static int ImageOf(int type) => type switch { Archer => 4483, Infantryman => 4683, _ => 4851 };
        private static int StrengthOf(int type) => type switch { Archer => 80, Infantryman => 120, _ => 200 };
        // In twelfths of the pace of everyone else.
        private const int UsualPace = 12;
        private static int PaceOf(int type) => type switch { Archer => 12, Infantryman => 9, _ => 21 };
        private static Recruit RecruitFor(int type) => type switch { Archer => Recruit.Archer, Infantryman => Recruit.Infantryman, _ => Recruit.Charioteer };

        public bool HasAllForts => _city.OwnCompanies().Count() >= Forts.Most;

        /// <summary>The soldiers of the fort that starts in the cell, with their company, which still has nobody.</summary>
        public void Build(BuildingKind kind, int x, int y)
        {
            int type = kind.Type switch { Forts.Archers => Archer, Forts.Charioteers => Charioteer, _ => Infantryman };
            var home = (X: x + Forts.ToGround.X, Y: y + Forts.ToGround.Y);
            if (_city.NewCompany() is not { } company || _city.NewBuildings(2) is not { Length: 2 } parts) return;
            var (fort, ground) = (parts[0], parts[1]);
            Place(fort, Forts.Fort, (x, y), Forts.Size);
            Place(ground, Forts.Ground, home, Forts.GroundSize);
            (fort.Soldiers, fort.Next, fort.Sector) = (type, ground.Id, Sector.Military);
            (ground.Previous, ground.Sector)        = (fort.Id, Sector.None);

            var names = _city.OwnCompanies().Select(each => each.Name).ToHashSet();
            company.Create(Enumerable.Range(0, Forts.Most).First(name => !names.Contains(name)), type, fort.Id, home);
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

            var recruiters = _city.Buildings().Where(b => b is { Type: BuildingCatalog.Recruiter, Workers: > 0 }).ToArray();
            if (recruiters.Length == 0) Warned?.Invoke(NeedsRecruiter);
            else if (type == Infantryman && recruiters.All(b => b.Goods < WeaponsPerSoldier)) Warned?.Invoke(NeedsWeapons);

            void Place(Building part, int partType, (int X, int Y) at, int size)
            {
                part.Create(partType, at.X, at.Y, size, scene.Map);
                foreach (var cell in CityScene.SquareFrom(part)) _city.SetBuildingAt(cell.X, cell.Y, part.Id);
            }
        }

        /// <summary>Another day: each company with room for it asks for a soldier, and the recruiters send those that are ready.</summary>
        public void Update()
        {
            Recount();
            foreach (var each in _city.OwnCompanies())
            {
                var company = each;
                company.Wanted = company is { IsHome: true, IsCursed: false, Count: < Company.Most } ? RecruitFor(company.SoldierType) : Recruit.None;
                company.IsStill = company.IsHome;
            }
        }

        /// <summary>Finds out who is in each company. Those behind take the places of the fallen.</summary>
        private void Recount()
        {
            var companies = _city.OwnCompanies().ToDictionary(company => company.Id);
            if (companies.Count == 0) return;
            foreach (var company in companies.Values) company.Dismiss();
            foreach (var soldier in _city.Figures().Where(f => IsSoldier(f.Type)))
                if (companies.TryGetValue(soldier.Company, out var company)) company.Enlist(soldier, StrengthOf(soldier.Type));
        }

        /// <summary>The recruiter sends a soldier every few days, depending on its workers.</summary>
        public void Train(Building recruiter)
        {
            if (recruiter.Type != BuildingCatalog.Recruiter || DaysToTrain(recruiter.Workers * 100 / Math.Max(1, scene.Models[recruiter.Type].Employees)) is not { } days) return;
            if (++recruiter.DaysOfTraining <= days) return;
            recruiter.DaysOfTraining = 0;

            var waiting = _city.OwnCompanies().Where(c => CanArm(recruiter, c.Wanted)).ToArray();
            if (waiting.Length == 0) return;
            var next = waiting.OrderByDescending(c => c.Wanted).ThenBy(c => Distance(_city.Building(c.Fort), recruiter)).First();
            if (walking.Appear(next.SoldierType, recruiter.Road, ToFort) is not { } soldier) return;
            (soldier.Company, soldier.IsAtRest, soldier.Direction) = (next.Id, true, 4);
            if (next.Wanted == Recruit.Infantryman) recruiter.Goods -= WeaponsPerSoldier;
            if (next.Wanted == Recruit.Charioteer) recruiter.Chariots -= WeaponsPerSoldier;
            bool isTaught = ClosestAcademy(_city.Building(next.Fort)) is { } academy && walking.Head(soldier, academy.Road);
            if (isTaught) soldier.Action = ToAcademy;
            Recount();
            next.Experience = Share(next.Experience, next.Count, isTaught ? AcademyExperience : 0);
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
            _city.Buildings().Where(b => b.Type == Academy && b.HasRoad && b.Workers >= scene.Models[Academy].Employees)
                .OrderBy(b => Distance(b, fort)).Select(b => (Building?)b).FirstOrDefault();

        private static int Distance(Building one, Building other) => Math.Max(Math.Abs(one.X - other.X), Math.Abs(one.Y - other.Y));

        private static bool CanArm(Building recruiter, Recruit wanted) => wanted switch
        {
            Recruit.Archer      => true, // they bring their own bows
            Recruit.Infantryman => recruiter.Goods >= WeaponsPerSoldier,
            Recruit.Charioteer  => recruiter.Chariots >= WeaponsPerSoldier,
            _                   => false,
        };

        private static int? DaysToTrain(int staff) => staff switch { >= 100 => 8, >= 75 => 12, >= 50 => 16, >= 25 => 32, >= 1 => 48, _ => null };

        public void Move(Figure soldier)
        {
            var company = _city.Company(soldier.Company);
            if (!company.IsOurs)
            {
                _city.DeleteFigure(soldier);
                return;
            }
            if (soldier.Action is not (Resting or Returning or ToAcademy or ToFort or FromAcademy)) return;

            var place  = Places[soldier.PlaceInCompany % Places.Length];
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
                if (soldier.Action == ToAcademy) soldier.Action = FromAcademy;
                else if (soldier.At == spot)
                {
                    _city.ClearRoute(soldier);
                    soldier.Action = Resting;
                    soldier.Stand();
                    break;
                }
                else if (soldier.Action == Resting) soldier.Action = Returning;
                if (walking.Head(soldier, spot)) continue;
                _city.DeleteFigure(soldier); // the fort is cut off
                return;
            }
            if (moves || soldier.Action == Resting) Show(soldier, moves);
        }

        /// <summary>The flag of the company moves, unless its soldiers rest.</summary>
        public void Wave(Figure standard)
        {
            var company = _city.Company(standard.Company);
            int kind    = company.SoldierType switch { Infantryman => 0, Archer => 1, _ => 2 };
            standard.Frame     = (byte)((standard.Frame + 1) % StandardFrames);
            standard.Image     = PoleImage + StandardStates - company.Morale / PerState;
            standard.CartImage = FlagImage + FlagImages * kind + (company.IsStill ? StillFlag : standard.Frame / 2);
        }

        /// <summary>What to draw for the standard, from the ground up.</summary>
        public VisibleStandard? Look(Figure standard)
        {
            var company = _city.Company(standard.Company);
            if (!company.IsOurs) return null;
            return new VisibleStandard(Find(standard.Image), Find(BadgeImage + StandardStates - (company.Experience + 3) / PerState),
                Find(standard.CartImage), Find(EmblemImage + company.Name));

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
            soldier.CartImage  = ChariotImage + soldier.Facing + ImagesPerStep * soldier.Frame;
            soldier.CartOffset = ChariotOffsets[soldier.Facing];
        }
    }
}
