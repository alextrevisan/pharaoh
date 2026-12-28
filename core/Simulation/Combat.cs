using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Fights between two or three people who meet in a cell, and what the archers shoot. The numbers of each type say
    /// how hard they hit and how much they endure.
    /// </summary>
    internal class Combat(CityScene scene, Walking walking, FigureModels models)
    {
        public const FigureAction Dying = (FigureAction)4, Fighting = (FigureAction)5;

        private const int BlowEvery = 12, FirstBlow = 24, MostFoes = 2, StepsToVanish = 128;
        private const int MostArmor = 20;
        private const int BackBonus = 4, FormationBonus = 4, MopUpBonus = 2;
        private const int MostExperience = 100;
        private const int FireAt = 7, AimFrames = 12, FineSteps = 4, LongestFlight = 120;
        private const int MissileHalt = 6, FightHalt = 6;
        private const int Sides = 8, MissileSides = 32;
        private const int Worried = 20, Spread = 10;

        // What a company loses in morale with each death: more, the fewer they are.
        private static readonly (int Share, int Loss)[] Losses = [(8, 5), (10, 7), (14, 10), (20, 12), (30, 15), (101, 20)];

        private readonly SavedCity _city = scene.City;

        /// <summary>The body of someone who died is about to go.</summary>
        public event Action<Figure>? Vanishing;

        /// <summary>Someone may be heard, fighting or at the end.</summary>
        public event Action<Figure, Cry>? Heard;

        public void Tell(Figure figure, Cry cry) => Heard?.Invoke(figure, cry);

        public FigureModels Models { get; set; } = models;

        private int Nation => _city.Scenario.Enemy;

        public FigureModel ModelOf(Figure figure) => Models.For(figure.Type, Nation);
        public FigureModel ModelOf(int type) => Models.For(type, Nation);

        public static bool IsFighting(Figure figure) => figure.Action is Fighting or Dying;

        private static bool IsAlive(Figure figure) => figure is { InUse: true, IsHidden: false } && figure.Action != Dying;
        private static bool IsShip(Figure figure) => Fleets.Has(figure.Type) || Navy.Has(figure.Type);

        private static bool AreHostile(FigureSide one, FigureSide other) => (one, other) switch
        {
            (FigureSide.Soldier, FigureSide.Enemy or FigureSide.Criminal)                      => true,
            (FigureSide.Enemy, FigureSide.Civilian or FigureSide.Soldier or FigureSide.Criminal) => true,
            (FigureSide.Criminal, FigureSide.Soldier or FigureSide.Enemy)                      => true,
            (FigureSide.Animal, FigureSide.Civilian or FigureSide.Soldier or FigureSide.Enemy or FigureSide.Criminal) => true,
            (FigureSide.Civilian or FigureSide.Soldier or FigureSide.Enemy or FigureSide.Criminal, FigureSide.Animal) => true,
            _ => false,
        };

        // ---- Hand to hand

        /// <summary>When someone gets to a cell, they fight whoever there is against them.</summary>
        public void Meet(Figure figure)
        {
            if (!IsAlive(figure) || IsFighting(figure) || IsShip(figure) || ModelOf(figure).Side is var side && side == FigureSide.None) return;
            foreach (var other in _city.FiguresAt(figure.At.X, figure.At.Y).ToArray())
            {
                if (other.Id == figure.Id || !IsAlive(other) || IsShip(other) || !AreHostile(side, ModelOf(other).Side)) continue;
                if (other.Action == Fighting && other.Foes >= MostFoes) continue;
                Start(figure, other);
                return;
            }
        }

        private void Start(Figure attacker, Figure other)
        {
            var from = other.At == other.Destination ? other.At : other.Previous;
            int side = Math.Max(0, Array.IndexOf(Paths.Directions, (Math.Sign(from.X - attacker.Previous.X), Math.Sign(from.Y - attacker.Previous.Y))));
            Engage(attacker, other, side, BlowEvery);
            if (other.Action != Fighting) Engage(other, attacker, (side + Sides / 2) % Sides, 0);
            else
            {
                other.SecondFoe = attacker.Id;
                other.Foes      = MostFoes;
            }
            foreach (var each in new[] { attacker, other })
                if (CompanyOf(each) is { } company) company.FightHalt = FightHalt;
        }

        private static void Engage(Figure figure, Figure foe, int side, int frame)
        {
            figure.ActionBefore = figure.Action;
            figure.Action       = Fighting;
            figure.FightSide    = (byte)side;
            figure.FightFrame   = (byte)frame;
            figure.Foe          = figure.FirstFoe = foe.Id;
            figure.Foes         = 1;
        }

        /// <summary>Another step of a fight, or of the end of who lost it.</summary>
        public void Continue(Figure figure)
        {
            if (figure.Action == Dying)
            {
                int first = figure.Image - DeathFrame(figure.Wait);
                if (++figure.Wait >= StepsToVanish)
                {
                    Vanishing?.Invoke(figure);
                    _city.DeleteFigure(figure);
                }
                else if (Beasts.Has(figure.Type)) Beasts.ShowFight(scene, figure);
                else figure.Image = first + DeathFrame(figure.Wait);
                return;
            }
            if (!CanFight(figure, figure.Foe) && figure.Foes > 1) (figure.Foe, figure.Foes) = (figure.Foe == figure.FirstFoe ? figure.SecondFoe : figure.FirstFoe, 1);
            if (!CanFight(figure, figure.Foe))
            {
                figure.Action     = figure.ActionBefore;
                figure.Foes       = 0;
                figure.FightFrame = 0;
                figure.Foe        = figure.FirstFoe = figure.SecondFoe = 0;
                return;
            }

            if (++figure.FightFrame >= FirstBlow)
            {
                var foe = _city.Figure(figure.Foe);
                figure.FightFrame = (byte)(ModelOf(foe).Side is FigureSide.Civilian or FigureSide.Criminal ? BlowEvery : 0);
                Strike(figure, foe);
                if (figure.Action != Fighting) return;
            }
            if (IsLoud(figure.Type)) Tell(figure, Cry.Attack);
            if (CompanyOf(figure) is { } company) company.FightHalt = FightHalt;
            if (Beasts.Has(figure.Type)) Beasts.ShowFight(scene, figure);
            else if (Fighters.FightOf(figure.Type, Nation) is { } fight)
            {
                figure.Image = fight + figure.FightSide + Sides * (Math.Max(0, figure.FightFrame - BlowEvery) / 2);
                if (Fighters.HasChariot(figure.Type)) Army.ShowChariot(figure, figure.FightSide, 0);
            }
            else if (Fighters.WalkOf(figure.Type, Nation) is { } walk) Walking.Animate(figure, walk);
        }

        // Beasts and guards are heard all the time that they fight, and the others with each blow.
        private static bool IsLoud(int type) => Beasts.Has(type) || type is Sentries.Sentry or 22 or 88 or Fighters.Bedouin;

        private static int DeathFrame(int wait) => (wait / 2) switch { < 4 => wait / 2, < 16 => 4, < 36 => 5, _ => 6 };

        private bool CanFight(Figure figure, int id) =>
            id > 0 && _city.Figure(id) is var foe && IsAlive(foe) && foe.At == figure.At && AreHostile(ModelOf(figure).Side, ModelOf(foe).Side) | AreHostile(ModelOf(foe).Side, ModelOf(figure).Side);

        private void Strike(Figure attacker, Figure foe)
        {
            var (own, other) = (ModelOf(attacker), ModelOf(foe));
            if (own.Attack <= 0) return;
            if (!IsLoud(attacker.Type)) Tell(attacker, Cry.Attack);
            int attack = own.Attack + AttackBonus(attacker, foe), armor = other.Armor + ArmorBonus(foe);
            Hurt(foe, (MostArmor - Math.Clamp(armor, 0, MostArmor)) * attack / MostArmor, attacker.Company);
        }

        private int AttackBonus(Figure attacker, Figure foe)
        {
            if (CompanyOf(attacker) is not { } company) return 0;
            // From behind, against someone busy with another.
            int bonus = foe.Foe != attacker.Id && IsAbout(foe.FightSide, attacker.FightSide) && attacker.Type is Army.Infantryman or Army.Charioteer ? BackBonus : 0;
            if (!company.IsStill || !IsAbout(attacker.FightSide, company.Front)) return bonus;
            return bonus + company.Formation switch
            {
                Formation.Column or Formation.Row when attacker.Type is Army.Infantryman => FormationBonus,
                Formation.MopUp => MopUpBonus,
                _ => 0,
            };
        }

        private int ArmorBonus(Figure figure)
        {
            if (CompanyOf(figure) is not { IsStill: true } company) return 0;
            if (!IsAbout(figure.FightSide, company.Front)) return -BackBonus;
            return company.Formation switch
            {
                Formation.Column or Formation.Row when figure.Type is Army.Infantryman => FormationBonus,
                Formation.MopUp => -MopUpBonus,
                _ => 0,
            };
        }

        private static bool IsAbout(int side, int other) => (side - other + Sides) % Sides is 0 or 1 or Sides - 1;

        /// <summary>Hurts someone, who may die of it. The company that did it learns, and the other one loses heart.</summary>
        private void Hurt(Figure figure, int damage, int byCompany)
        {
            if (IsShip(figure) || figure.Type == Fishing.Boat)
            {
                figure.Life = Math.Max(0, figure.Life - Math.Max(0, damage)); // and it sinks in its next step
                return;
            }
            if (figure.Type == Ships.Ship)
            {
                if (damage > 0) (figure.Action, figure.Wait) = (Dying, 0); // those of the merchants take no blow at all
                return;
            }
            int total = figure.Damage + Math.Max(0, damage);
            var side  = ModelOf(figure).Side;
            if (total <= ModelOf(figure).Strength)
            {
                figure.Damage = (byte)Math.Min(byte.MaxValue, total);
                return;
            }
            figure.Damage     = byte.MaxValue;
            figure.Image      = Fighters.DeathOf(figure, Nation);
            figure.Action     = Dying;
            figure.Wait       = 0;
            figure.CartImage  = 0;
            Tell(figure, Cry.Death);
            if (byCompany > 0 && side is not (FigureSide.Criminal or FigureSide.Animal) && _city.Company(byCompany) is { IsOurs: true } winner)
                winner.Experience = Math.Min(MostExperience, winner.Experience + 1);
            if (CompanyOf(figure) is { } loser) Dishearten(loser);
        }

        private void Dishearten(Company company)
        {
            int id = company.Id, share = 100 / Math.Max(1, _city.Figures().Count(each => each.Company == id && IsAlive(each) && CompanyOf(each) != null));
            company.Morale -= Losses.First(each => share < each.Share).Loss;
        }

        /// <summary>Once a day, the companies that lost heart give up. That discourages their own, and encourages the others.</summary>
        public void GiveUp()
        {
            foreach (var each in _city.AllCompanies().Where(each => each.IsArmy).ToArray())
            {
                var company = each;
                if (company.IsFleeing || company.Morale > Worried || company.IsOurs && (company.IsHome || company.IsAway || company.Count == 0)) continue;
                foreach (var one in _city.AllCompanies().Where(one => one.IsArmy))
                {
                    var other = one;
                    other.Morale += other.IsOurs == company.IsOurs ? -Spread : Spread;
                }
                company.IsFleeing = true;
            }
        }

        /// <summary>Which way a company faces, now that it is in this place.</summary>
        public void Turn(Company company, (int X, int Y) at)
        {
            var before = company.Before == default ? at : company.Before;
            var (x, y) = (Math.Sign(at.X - before.X), Math.Sign(at.Y - before.Y));
            bool isWide = Math.Abs(at.X - before.X) > Math.Abs(at.Y - before.Y);
            int north = Array.IndexOf(Paths.Directions, (0, -1)), south = Array.IndexOf(Paths.Directions, (0, 1));
            int east = Array.IndexOf(Paths.Directions, (1, 0)), west = Array.IndexOf(Paths.Directions, (-1, 0));
            company.Before = at;
            if (company.MissileHalt > 0)
            {
                company.Front = _city.Figure(company.FirstSoldier).Facing;
                return;
            }
            bool byRow = company.Formation is Formation.Row or Formation.LooseColumn || company.Formation == Formation.Charge && isWide;
            if (byRow) company.Front = x < 0 ? west : x > 0 ? east : company.Front;
            else if (company.Formation is Formation.Column or Formation.LooseRow or Formation.Charge) company.Front = y < 0 ? north : y > 0 ? south : company.Front;
        }

        /// <summary>The company of a soldier, ours or of an enemy.</summary>
        private Company? CompanyOf(Figure figure) =>
            (Army.IsSoldier(figure.Type) || Fighters.IsEnemy(figure.Type)) && figure.Company > 0 && _city.Company(figure.Company) is { InUse: true } company ? company : null;

        // ---- From afar

        /// <summary>The closest one on land against this figure, no farther than so many cells.</summary>
        public Figure? ClosestFoe(Figure figure, (int X, int Y) from, int reach, params FigureSide[] sides) => Closest(figure, from, reach, false, sides);

        private Figure? Closest(Figure figure, (int X, int Y) from, int reach, bool canBeShip, FigureSide[] sides)
        {
            Figure? closest = null;
            int shortest = reach + 1;
            foreach (var other in _city.Figures())
            {
                if (Distance(other.At, from) >= shortest || !IsAlive(other) || other.Id == figure.Id || IsShip(other) && !canBeShip || !sides.Contains(ModelOf(other).Side)) continue;
                (closest, shortest) = (other, Distance(other.At, from));
            }
            return closest;
        }

        // ---- Who goes after whom

        /// <summary>The one that a figure is after, while it lives.</summary>
        public Figure? QuarryOf(Figure figure) =>
            figure.Quarry is > 0 and var id && _city.Figure(id) is var quarry && IsAlive(quarry) && AreHostile(ModelOf(figure).Side, ModelOf(quarry).Side) ? quarry : null;

        /// <summary>
        /// Chooses someone of a side to go after, so that each takes a different one: whoever is already chased counts as twice
        /// as far, or comes after all the others. In the original any number may go after the same one, but only two can hit
        /// them, so here the others keep their places, unless they shoot.
        /// </summary>
        public Figure? Choose(Figure figure, FigureSide side, bool isChasedLast, Func<Figure, bool> suits)
        {
            const int last = 10000;
            var fights = CellsOfFights(figure.IsOpposed);
            bool shoots = ModelOf(figure).MissileAttack > 0;
            var chasers = _city.Figures().Where(each => each.Quarry != 0 && each.Id != figure.Id && IsAlive(each) && each.IsOpposed == figure.IsOpposed).ToLookup(each => each.Quarry);
            Figure? best = null;
            int shortest = int.MaxValue;
            foreach (var other in _city.Figures())
            {
                if (!IsAlive(other) || IsShip(other) || ModelOf(other).Side != side) continue;
                int distance = Distance(other.At, figure.At);
                if (distance >= shortest || fights.Contains(other.At) || !suits(other)) continue;
                int others = chasers[other.Id].Count();
                if (others >= MostFoes && !shoots) continue;
                if (others > 0) distance = isChasedLast ? distance + last : 2 * distance;
                if (distance < shortest) (best, shortest) = (other, distance);
            }
            if (best is { } quarry) figure.Chase(quarry);
            return best;
        }

        /// <summary>Where someone of the army that attacks, or of the city, is fighting. Their own walk around these cells.</summary>
        public HashSet<(int X, int Y)> CellsOfFights(bool ofThoseWhoAttack) =>
            _city.Figures().Where(figure => figure.Action == Fighting && figure.IsOpposed == ofThoseWhoAttack).Select(figure => figure.At).ToHashSet();

        public static int Distance((int X, int Y) one, (int X, int Y) other) => Math.Max(Math.Abs(one.X - other.X), Math.Abs(one.Y - other.Y));

        /// <summary>An archer looks for someone within reach, and shoots. True while it stands doing it.</summary>
        public bool Shoot(Figure archer, params FigureSide[] at)
        {
            var model = ModelOf(archer);
            if (model.MissileAttack <= 0) return false;
            if (archer.FightFrame == 0)
            {
                if (++archer.ShotDelay < model.Rate) return false;
                archer.ShotDelay = 0;
                if (Closest(archer, archer.At, model.Range, true, at) is not { } found) return false;
                archer.Target     = found.Id;
                archer.FightFrame = 1;
            }
            if (++archer.FightFrame == FireAt && _city.Figure(archer.Target) is var target && IsAlive(target)) Launch(archer, target);
            if (_city.Figure(archer.Target) is { InUse: true } aim) archer.LookAt(aim.At);
            if (archer.FightFrame >= FirstBlow) archer.FightFrame = 0;
            if (Fighters.FightOf(archer.Type, Nation) is { } fight)
                archer.Image = fight + archer.Facing + Sides * Math.Min(AimFrames - 1, (int)archer.FightFrame);
            return archer.FightFrame > 0;
        }

        /// <summary>A ship shoots at whoever it chooses, now and then, without stopping. Those of the city shoot arrows, and the others spears.</summary>
        public void Throw(Figure ship, Func<Figure?> choose)
        {
            if (++ship.ShotDelay <= ModelOf(ship).Rate) return;
            ship.ShotDelay = 0;
            if (choose() is { } target) Launch(ship, target);
        }

        private void Launch(Figure archer, Figure target)
        {
            int type = Fighters.IsEnemy(archer.Type) || Fleets.Has(archer.Type) ? Fighters.Spear : Fighters.Arrow;
            if (walking.Appear(type, archer.At, default) is not { } missile) return;
            Tell(archer, Cry.Attack);
            missile.Fine     = archer.Fine;
            missile.Company  = archer.Company;
            missile.Resource = (byte)archer.Type;
            Walking.Aim(missile, target.At);
            var (x, y) = (missile.FineTarget.X - missile.Fine.X, missile.FineTarget.Y - missile.Fine.Y);
            // From the north, clockwise.
            int side = (int)Math.Round(Math.Atan2(x, -y) / (2 * Math.PI) * MissileSides);
            missile.Image = Fighters.MissileOf(type) + (side + MissileSides) % MissileSides;
            if (CompanyOf(archer) is { } company) company.MissileHalt = MissileHalt;
        }

        /// <summary>A missile flies until it hits someone or the ground.</summary>
        public void Fly(Figure missile)
        {
            var enemies = missile.Type == Fighters.Arrow ? new[] { FigureSide.Enemy } : [FigureSide.Soldier, FigureSide.Civilian];
            for (int i = 0; i < FineSteps; i++)
            {
                bool isFlying = ++missile.Wait <= LongestFlight && walking.Approach(missile);
                foreach (var each in _city.FiguresAt(missile.At.X, missile.At.Y).ToArray())
                {
                    if (!IsAlive(each) || !enemies.Contains(ModelOf(each).Side) && !(missile.Type == Fighters.Spear && each.Type is Fishing.Boat or Ships.Ship)) continue;
                    int attack = Models.For(missile.Resource, Nation).MissileAttack, armor = Math.Clamp(ModelOf(each).MissileArmor, 0, MostArmor);
                    Hurt(each, (MostArmor - armor) * attack / MostArmor, missile.Company);
                    if (CompanyOf(each) is { } company) (company.MissileAlert, company.ShotBy) = (MissileHalt, missile.Company);
                    _city.DeleteFigure(missile);
                    return;
                }
                if (isFlying) continue;
                _city.DeleteFigure(missile);
                return;
            }
        }
    }
}
