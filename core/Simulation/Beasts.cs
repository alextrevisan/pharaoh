using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The beasts of the map. Hippopotamuses and crocodiles rest and now and then swim to a cell of water beside theirs,
    /// and hyenas stroll around the place they come from. They do not attack anyone yet.
    /// </summary>
    internal class Beasts(CityScene scene, Walking walking)
    {
        public const int Crocodile = 82, Hyena = 83, Hippopotamus = 84;

        private const FigureAction Strolling = (FigureAction)9, Resting = (FigureAction)18, Moving = (FigureAction)19;
        private const int ShortestRest = 250, LongestRest = 350, MoveShare = 30; // in steps, and percent of the times
        private const int StrollReach = 3;

        /// <summary>First images and how many frames they have. Those of the water are for when there is only water around.</summary>
        private sealed record Look(int Walk, int Rest, int Swim, int Float, int WalkFrames = 12, int RestFrames = 12, int SwimFrames = 12, int Pace = 12, int SwimPace = 6);

        private const int Main = 683, Ambient = 15831; // what separates the number of an image from its place in the archive
        private static readonly Dictionary<int, Look> Looks = new()
        {
            [Hippopotamus] = new(Ambient + 773, Ambient + 1221, Ambient + 933, Ambient + 1125, Pace: 9, SwimPace: 4),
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
            if (beast.Action is Moving or Strolling)
            {
                if (!walking.Walk(beast, IsInDeep(beast) ? look.SwimPace : look.Pace)) Choose(beast);
            }
            else if (--beast.Wait <= 0) Choose(beast);
            Show(beast, turns: true);
        }

        private void Choose(Figure beast)
        {
            _city.ClearRoute(beast);
            if (scene.Random.Next(100) < MoveShare && (beast.Type == Hyena ? Stroll(beast) : Swim(beast))) return;
            (beast.Action, beast.Wait) = (Resting, scene.Random.Next(ShortestRest, LongestRest));
        }

        /// <summary>Sets out to the first cell of water beside it, from a random side on.</summary>
        private bool Swim(Figure beast)
        {
            int first = scene.Random.Next(Paths.Directions.Length);
            for (int i = 0; i < Paths.Directions.Length; i++)
            {
                int side = (first + i) % Paths.Directions.Length;
                var to   = (X: beast.At.X + Paths.Directions[side].X, Y: beast.At.Y + Paths.Directions[side].Y);
                if (!IsWater(to) || !walking.Follow(beast, to, [(byte)side])) continue;
                beast.Action = Moving;
                return true;
            }
            return false;
        }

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
            var (first, frames) = (beast.Action is Moving or Strolling, isInDeep) switch
            {
                (true, true)   => (look.Swim, look.SwimFrames),
                (true, false)  => (look.Walk, look.WalkFrames),
                (false, true)  => (look.Float, look.SwimFrames),
                (false, false) => (look.Rest, look.RestFrames),
            };
            beast.Frame = (byte)((beast.Frame + (turns ? 1 : 0)) % frames);
            beast.Image = first + beast.Facing % Paths.Directions.Length + Paths.Directions.Length * beast.Frame;
        }

        private bool IsWater((int X, int Y) at) => scene.Map.Contains(at.X, at.Y) && (scene.Map.TerrainAt(at.X, at.Y) & Terrain.Water) != 0;

        /// <summary>There is water in its cell and in all of those around.</summary>
        private bool IsInDeep(Figure beast) =>
            IsWater(beast.At) && Paths.Directions.All(side => IsWater((beast.At.X + side.X, beast.At.Y + side.Y)));
    }
}
