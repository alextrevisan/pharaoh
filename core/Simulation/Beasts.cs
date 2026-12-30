using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The beasts of the map. Those of the land rest or stand, and then stroll to another cell of the place of their
    /// herd. Hippopotamuses and crocodiles rest, swim to a cell of water beside theirs or open their
    /// mouths. What the ones of the water do next depends on what
    /// they have just done, with the odds of the original. While they rest they look for someone nearby to go after, but
    /// those of the water never leave it.
    /// </summary>
    internal class Beasts(CityScene scene, Walking walking, Combat combat, Herds herds)
    {
        public const int Crocodile = FigureType.Crocodile, Hyena = FigureType.Hyena, Hippopotamus = FigureType.Hippopotamus, Asp = FigureType.Asp, Lion = FigureType.Lion, Scorpion = FigureType.Scorpion;

        private const FigureAction Deciding = (FigureAction)8, Strolling = (FigureAction)9, Resting = (FigureAction)18, Moving = (FigureAction)19, Hunting = (FigureAction)21, Yawning = (FigureAction)26, Standing = (FigureAction)19, Unborn = (FigureAction)24;
        private const int ShortestRest = 250, LongestRest = 350; // in steps
        private const int YawnFrames = 12, WidestYawn = 5, YawnPause = 20; // the mouth stays open for some steps
        private const int HerdReach = 1;

        /// <summary>First images and how many frames they have. Those of the water are for when there is only water around.</summary>
        private sealed record Look(int Walk, int Rest, int Swim, int Float, int WalkFrames = 12, int RestFrames = 12, int SwimFrames = 12, int Pace = 12, int SwimPace = 6, int? Yawn = null,
            int Fight = 0, int FightFrames = 12, int SwimFight = 0, int Death = 0, int DeathFrames = 8, int Stand = 0, int StandFrames = 6, int StepsPerPose = 1, bool FallsToItsSide = false);

        private const int Main = 683, Ambient = 15831, Second = 20884; // what separates the number of an image from its place in the archive
        private static readonly Dictionary<int, Look> Looks = new()
        {
            [Hippopotamus] = new(Ambient + 773, Ambient + 1221, Ambient + 933, Ambient + 1125, Pace: 9, SwimPace: 4, Yawn: Ambient + 1029,
                Fight: Ambient + 1221, SwimFight: Ambient + 1125, Death: Ambient + 869),
            [Crocodile]    = new(Main + 1373, Main + 1373, Main + 1533, Main + 1621, RestFrames: 1, SwimFrames: 11,
                Fight: Main + 1477, FightFrames: 7, SwimFight: Main + 1477, Death: Main + 1469),
            [Hyena]        = new(Main + 8110, Main + 8260, Main + 8110, Main + 8260, RestFrames: 6, Pace: 15,
                Fight: Main + 8206, FightFrames: 6, Death: Main + 8254, DeathFrames: 6, Stand: Main + 8308),
            [Asp]          = new(Second, Second + 294, Second, Second + 294, RestFrames: 6, Pace: 15,
                Fight: Second + 96, FightFrames: 6, Death: Second + 288, DeathFrames: 6, Stand: Second + 294),
            [Lion]         = new(Second + 390, Second + 614, Second + 390, Second + 614, WalkFrames: 11, RestFrames: 10, Pace: 15,
                Fight: Second + 478, FightFrames: 11, Death: Second + 566, DeathFrames: 6, Stand: Second + 694, StandFrames: 4, StepsPerPose: 2, FallsToItsSide: true),
            [Scorpion]     = new(Second + 726, Second + 924, Second + 726, Second + 924, RestFrames: 6,
                Fight: Second + 822, FightFrames: 6, Death: Second + 918, DeathFrames: 6, Stand: Second + 924),
        };

        // How many steps of rest there are between two looks around, and how many cells away they see.
        private static readonly Dictionary<int, (int Steps, int Reach)> Senses = new() { [Hippopotamus] = (90, 4), [Crocodile] = (50, 2), [Hyena] = (16, 10), [Asp] = (30, 6), [Lion] = (18, 14), [Scorpion] = (20, 6) };
        // The shortest and the longest rest of those of the land.
        private static readonly Dictionary<int, (int From, int To)> Rests = new() { [Hyena] = (150, 250), [Asp] = (0, 100), [Lion] = (150, 350), [Scorpion] = (0, 100) };
        private const int StepsPerCell = 18; // that they go after someone, for each cell that they see
        private const int Ripple = Ambient + 214, RippleFrames = 23; // what is seen of one that dies in deep water
        private const int LongestAttack = 200;

        private readonly SavedCity _city = scene.City;

        public static bool Has(int type) => Looks.ContainsKey(type);
        /// <summary>It is dying, and its image depends on the side that it looks to.</summary>
        internal static bool LiesOnItsSide(Figure beast) => Looks.TryGetValue(beast.Type, out var look) && look.FallsToItsSide && beast.Image is < Ripple or >= Ripple + RippleFrames;

        /// <summary>The files of the missions were made with other image numbers, so those in them are of no use.</summary>
        public void Show()
        {
            foreach (var beast in _city.Figures().Where(f => Has(f.Type) && !Combat.IsFighting(f))) Show(beast, turns: false);
        }

        public void Move(Figure beast)
        {
            var look = Looks[beast.Type];
            if (IsOfLand(beast))
            {
                MoveOnLand(beast, look);
                Show(beast, turns: true);
                return;
            }
            bool isTurning = true;
            if (beast.Action is Moving or Strolling)
            {
                if (!walking.Walk(beast, IsInDeep(beast) ? look.SwimPace : look.Pace) && !(beast.Action == Strolling && Return(beast))) Choose(beast);
            }
            else if (beast.Action == Hunting) Hunt(beast, look);
            else if (beast.Action == Yawning)
            {
                if (beast.Frame == WidestYawn && beast.Wait > 0) (beast.Wait, isTurning) = (beast.Wait - 1, false);
                else if (beast.Frame >= YawnFrames - 1) Choose(beast);
            }
            else if (beast.IsHidden && beast.Action == Unborn) beast.IsHidden = --beast.Wait > 0;
            else if (--beast.Wait <= 0 && !(beast.Action == Resting && Return(beast))) Choose(beast);
            else if (beast.Action == Resting) LookForPrey(beast);
            Show(beast, isTurning);
        }

        private static bool IsOfLand(Figure beast) => Rests.ContainsKey(beast.Type);

        private void MoveOnLand(Figure beast, Look look)
        {
            switch (beast.Action)
            {
                case Strolling when walking.Walk(beast, look.Pace): return;
                case Hunting: Hunt(beast, look); return;
                case Resting when --beast.Wait > 0: LookForPrey(beast); return;
                case Resting when Stroll(beast): return;
                case Standing when --beast.Wait > 0: return;
                case Unborn when --beast.Wait > 0: return;
                default: Settle(beast); return;
            }
        }

        private void Settle(Figure beast)
        {
            var (from, to) = Rests[beast.Type];
            _city.FigureStore.ClearRoute(beast);
            (beast.Action, beast.Wait, beast.Frame, beast.IsHidden) = (scene.Random.Next(2) == 0 ? Resting : Standing, scene.Random.Next(from, to), 0, false);
        }

        private void LookForPrey(Figure beast)
        {
            var (steps, reach) = Senses[beast.Type];
            if (++beast.Hunger < steps) return;
            beast.Hunger = 0;
            GoAfterSomeone(beast, reach, reach * StepsPerCell);
        }

        private bool GoAfterSomeone(Figure beast, int reach, int steps)
        {
            if (combat.ClosestFoe(beast, beast.At, reach, Prey) is not { } prey || !Chase(beast, prey)) return false;
            (beast.Action, beast.Target, beast.Wait, beast.Frame) = (Hunting, prey.Id, steps, 0);
            return true;
        }

        /// <summary>Goes after someone, who may move meanwhile, until it gets tired. There is a fight if they meet.</summary>
        private void Hunt(Figure beast, Look look)
        {
            bool isWalking = walking.Walk(beast, IsInDeep(beast) ? look.SwimPace : look.Pace);
            var prey = _city.Figure(beast.Target);
            if (--beast.Wait > 0 && prey is { InUse: true, IsHidden: false } && prey.Action != Combat.Dying
                && (prey.At == beast.Destination ? isWalking : !Walking.IsAtCrossing(beast) || Chase(beast, prey))) return;
            (beast.Target, beast.Hunger) = (0, 0);
            if (!IsOfLand(beast)) Choose(beast);
            else if (!Stroll(beast)) Settle(beast);
        }

        private bool Chase(Figure beast, Figure prey)
        {
            _city.FigureStore.ClearRoute(beast);
            return IsOfLand(beast) ? walking.Head(beast, prey.At) : walking.Head(beast, prey.At, (x, y) => IsWater((x, y)) && !IsFloodplain((x, y)));
        }

        private static readonly FigureSide[] Prey = [FigureSide.Civilian, FigureSide.Soldier, FigureSide.Enemy, FigureSide.Criminal];

        /// <summary>First image of a beast that dies.</summary>
        public static int DeathOf(Figure beast) => Looks[beast.Type] is var look && look.FallsToItsSide ? look.Death + beast.Facing % Paths.Directions.Length : look.Death;

        /// <summary>The image of one that fights towards a side, or that is dying.</summary>
        public static void ShowFight(CityScene scene, Figure beast)
        {
            var look = Looks[beast.Type];
            if (beast.Action == Combat.Dying)
            {
                var (first, frames) = IsInDeep(scene, beast) ? (Ripple, RippleFrames) : (look.Death, look.DeathFrames);
                int pose = Math.Min(beast.Wait, frames - 1);
                beast.Image = look.FallsToItsSide ? first + beast.Facing % Paths.Directions.Length + Paths.Directions.Length * pose : first + pose;
                return;
            }
            beast.Frame = (byte)((beast.Frame + 1) % look.FightFrames);
            beast.Image = (IsInDeep(scene, beast) ? look.SwimFight : look.Fight) + beast.FightSide + Paths.Directions.Length * beast.Frame;
        }

        /// <summary>Percent of the times that it moves and that it rests after what it has just done. It yawns the others.</summary>
        internal static (int Moves, int Rests) OddsAfter(int type, FigureAction done) => (type, done) switch
        {
            (_, Deciding)           => (50, 50),
            (Hippopotamus, Moving)  => (75, 5),
            (Hippopotamus, Yawning) => (90, 1),
            (Hippopotamus, Resting) => (29, 70), // and the other time it goes after someone, from farther away
            (Hippopotamus, _)       => (29, 71),
            (_, Moving)             => (90, 10),
            _                       => (25, 75),
        };

        private void Choose(Figure beast)
        {
            var (move, rest) = OddsAfter(beast.Type, beast.Action);
            bool wasResting = beast.Action == Resting;
            int drawn = scene.Random.Next(100);
            _city.FigureStore.ClearRoute(beast);
            beast.Frame = 0;
            if (drawn < move && (Swim(beast))) return;
            bool isAttacking = beast.Type == Hippopotamus && wasResting && drawn >= move + rest;
            if (isAttacking && GoAfterSomeone(beast, 2 * Senses[beast.Type].Reach, LongestAttack)) return;
            (beast.Action, beast.Wait) = isAttacking || drawn < move + rest ? (Resting, scene.Random.Next(ShortestRest, LongestRest)) : (Yawning, YawnPause);
        }

        /// <summary>Sets out to the first cell of water beside it, from a random side on.</summary>
        private bool Swim(Figure beast)
        {
            int first = scene.Random.Next(Paths.Directions.Length);
            for (int i = 0; i < Paths.Directions.Length; i++)
                if (Swim(beast, (first + i) % Paths.Directions.Length, Moving)) return true;
            return false;
        }

        private bool Swim(Figure beast, int side, FigureAction action)
        {
            var to = Beside(beast.At, side);
            if (!IsWater(to) || IsFloodplain(to) || !walking.Follow(beast, to, [(byte)side])) return false;
            beast.Action = action;
            return true;
        }

        /// <summary>After a rest it goes back towards the place of its herd, if it is away from it.</summary>
        private bool Return(Figure beast)
        {
            int away = Combat.Distance(beast.At, beast.Source);
            if (away <= HerdReach) return false;
            _city.FigureStore.ClearRoute(beast);
            return Enumerable.Range(0, Paths.Directions.Length)
                .Where(side => Combat.Distance(Beside(beast.At, side), beast.Source) < away)
                .Any(side => Swim(beast, side, Strolling));
        }

        private static (int X, int Y) Beside((int X, int Y) at, int side) => (at.X + Paths.Directions[side].X, at.Y + Paths.Directions[side].Y);

        private bool Stroll(Figure beast)
        {
            _city.FigureStore.ClearRoute(beast);
            if (!herds.SendNearHerd(beast)) return false;
            (beast.Action, beast.Frame) = (Strolling, 0);
            return true;
        }

        private void Show(Figure beast, bool turns)
        {
            var look = Looks[beast.Type];
            if (IsOfLand(beast))
            {
                var (from, poses) = beast.Action switch { Resting => (look.Rest, look.RestFrames), Standing or Unborn => (look.Stand, look.StandFrames), _ => (look.Walk, look.WalkFrames) };
                int perPose = beast.Action == Standing ? look.StepsPerPose : 1;
                beast.Frame = (byte)((beast.Frame + (turns ? 1 : 0)) % (poses * perPose));
                beast.Image = from + beast.Facing % Paths.Directions.Length + Paths.Directions.Length * (beast.Frame / perPose);
                return;
            }
            bool isInDeep = IsInDeep(beast);
            bool isYawning = beast.Action == Yawning;
            var (first, frames) = (beast.Action is Moving or Strolling or Hunting, isInDeep) switch
            {
                _ when isYawning => (isInDeep ? look.Yawn ?? look.Float : look.Walk, YawnFrames), // by the shore it only stands
                (true, true)   => (look.Swim, look.SwimFrames),
                (true, false)  => (look.Walk, look.WalkFrames),
                (false, true)  => (look.Float, look.SwimFrames),
                (false, false) => (look.Rest, look.RestFrames),
            };
            beast.Frame = (byte)((beast.Frame + (turns ? 1 : 0)) % frames);
            beast.Image = first + beast.Facing % Paths.Directions.Length + Paths.Directions.Length * (isYawning && !isInDeep ? 0 : beast.Frame);
        }

        private bool IsWater((int X, int Y) at) => IsWater(scene, at);
        private static bool IsWater(CityScene scene, (int X, int Y) at) => scene.Map.Contains(at.X, at.Y) && (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;

        /// <summary>The flood wets it, and would leave the beast on dry land when it goes.</summary>
        private bool IsFloodplain((int X, int Y) at) => (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0;

        /// <summary>There is water in its cell and in all of those around.</summary>
        private static bool IsInDeep(CityScene scene, Figure beast) =>
            IsWater(scene, beast.At) && Paths.Directions.All(side => IsWater(scene, (beast.At.X + side.X, beast.At.Y + side.Y)));
        private bool IsInDeep(Figure beast) => IsInDeep(scene, beast);
    }
}
