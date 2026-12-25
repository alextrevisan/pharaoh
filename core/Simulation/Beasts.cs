using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The beasts of the map. Hippopotamuses and crocodiles rest, swim to a cell of water beside theirs or open their
    /// mouths, and hyenas stroll around the place they come from. What the ones of the water do next depends on what
    /// they have just done, with the odds of the original. They do not attack anyone yet.
    /// </summary>
    internal class Beasts(CityScene scene, Walking walking)
    {
        public const int Crocodile = 82, Hyena = 83, Hippopotamus = 84;

        private const FigureAction Deciding = (FigureAction)8, Strolling = (FigureAction)9, Resting = (FigureAction)18, Moving = (FigureAction)19, Yawning = (FigureAction)26;
        private const int ShortestRest = 250, LongestRest = 350, StrollShare = 30; // in steps, and percent of the times
        private const int YawnFrames = 12, WidestYawn = 5, YawnPause = 20; // the mouth stays open for some steps
        private const int StrollReach = 3, HerdReach = 1;

        /// <summary>First images and how many frames they have. Those of the water are for when there is only water around.</summary>
        private sealed record Look(int Walk, int Rest, int Swim, int Float, int WalkFrames = 12, int RestFrames = 12, int SwimFrames = 12, int Pace = 12, int SwimPace = 6, int? Yawn = null);

        private const int Main = 683, Ambient = 15831; // what separates the number of an image from its place in the archive
        private static readonly Dictionary<int, Look> Looks = new()
        {
            [Hippopotamus] = new(Ambient + 773, Ambient + 1221, Ambient + 933, Ambient + 1125, Pace: 9, SwimPace: 4, Yawn: Ambient + 1029),
            [Crocodile]    = new(Main + 1373, Main + 1373, Main + 1533, Main + 1621, RestFrames: 1, SwimFrames: 11),
            [Hyena]        = new(Main + 8110, Main + 8260, Main + 8110, Main + 8260, RestFrames: 6, Pace: 15),
        };

        private readonly SavedCity _city = scene.City;

        public static bool Has(int type) => Looks.ContainsKey(type);

        /// <summary>The files of the missions were made with other image numbers, so those in them are of no use.</summary>
        public void Show()
        {
            foreach (var beast in _city.Figures().Where(f => Has(f.Type) && !Combat.IsFighting(f))) Show(beast, turns: false);
        }

        public void Move(Figure beast)
        {
            var look = Looks[beast.Type];
            bool isTurning = true;
            if (beast.Action is Moving or Strolling)
            {
                if (!walking.Walk(beast, IsInDeep(beast) ? look.SwimPace : look.Pace) && !(beast.Action == Strolling && Return(beast))) Choose(beast);
            }
            else if (beast.Action == Yawning)
            {
                if (beast.Frame == WidestYawn && beast.Wait > 0) (beast.Wait, isTurning) = (beast.Wait - 1, false);
                else if (beast.Frame >= YawnFrames - 1) Choose(beast);
            }
            else if (--beast.Wait <= 0 && !(beast.Action == Resting && Return(beast))) Choose(beast);
            Show(beast, isTurning);
        }

        /// <summary>Percent of the times that it moves and that it rests after what it has just done. It yawns the others.</summary>
        internal static (int Moves, int Rests) OddsAfter(int type, FigureAction done) => (type, done) switch
        {
            (Hyena, _)              => (StrollShare, 100 - StrollShare),
            (_, Deciding)           => (50, 50),
            (Hippopotamus, Moving)  => (75, 5),
            (Hippopotamus, Yawning) => (90, 1),
            (Hippopotamus, _)       => (29, 71), // one of these is for going after a figure nearby
            (_, Moving)             => (90, 10),
            _                       => (25, 75),
        };

        private void Choose(Figure beast)
        {
            var (move, rest) = OddsAfter(beast.Type, beast.Action);
            int drawn = scene.Random.Next(100);
            _city.ClearRoute(beast);
            beast.Frame = 0;
            if (drawn < move && (beast.Type == Hyena ? Stroll(beast) : Swim(beast))) return;
            (beast.Action, beast.Wait) = drawn < move + rest ? (Resting, scene.Random.Next(ShortestRest, LongestRest)) : (Yawning, YawnPause);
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
            if (beast.Type == Hyena || away <= HerdReach) return false;
            _city.ClearRoute(beast);
            return Enumerable.Range(0, Paths.Directions.Length)
                .Where(side => Combat.Distance(Beside(beast.At, side), beast.Source) < away)
                .Any(side => Swim(beast, side, Strolling));
        }

        private static (int X, int Y) Beside((int X, int Y) at, int side) => (at.X + Paths.Directions[side].X, at.Y + Paths.Directions[side].Y);

        private bool Stroll(Figure beast)
        {
            var to = (X: beast.Source.X + scene.Random.Next(-StrollReach, StrollReach + 1), Y: beast.Source.Y + scene.Random.Next(-StrollReach, StrollReach + 1));
            if (to == beast.At || !scene.Map.Contains(to.X, to.Y) || !walking.Head(beast, to)) return false;
            beast.Action = Strolling;
            return true;
        }

        private void Show(Figure beast, bool turns)
        {
            var look = Looks[beast.Type];
            bool isInDeep = IsInDeep(beast);
            bool isYawning = beast.Action == Yawning;
            var (first, frames) = (beast.Action is Moving or Strolling, isInDeep) switch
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

        private bool IsWater((int X, int Y) at) => scene.Map.Contains(at.X, at.Y) && (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;

        /// <summary>The flood wets it, and would leave the beast on dry land when it goes.</summary>
        private bool IsFloodplain((int X, int Y) at) => (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Floodplain) != 0;

        /// <summary>There is water in its cell and in all of those around.</summary>
        private bool IsInDeep(Figure beast) =>
            IsWater(beast.At) && Paths.Directions.All(side => IsWater((beast.At.X + side.X, beast.At.Y + side.Y)));
    }
}
