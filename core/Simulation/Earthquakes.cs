using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// The ground opens in the place that the map says, and from there four cracks grow at random for a while. They bring
    /// down what they meet, except monuments, and cannot be repaired. No mission of the campaign has them.
    /// </summary>
    internal class Earthquakes(CityScene scene, Fires fires)
    {
        private const int StepsPerStrength = 25, Cracks = 4;
        private const EventTrigger NotByDate = EventTrigger.OnlyByEvent | EventTrigger.Spent;

        // Which crack grows, and to where, with the same chance for each line.
        private static readonly (int Crack, int X, int Y)[] Ways =
        [
            (0, 0, -1), (1, 1, 0), (2, 0, 1), (3, -1, 0), (0, 0, -1), (0, -1, 0), (0, 1, 0), (1, 1, 0),
            (1, 0, -1), (1, 0, 1), (2, 0, 1), (2, -1, 0), (2, 1, 0), (3, -1, 0), (3, 0, -1), (3, 0, 1),
        ];

        private readonly SavedCity _city = scene.City;

        /// <summary>The ground opened there.</summary>
        public event Action<(int X, int Y)>? Opened;
        public event Action<ScenarioEvent, (int X, int Y)>? Began;

        /// <summary>Whether the cell is of a monument, which an earthquake does not harm.</summary>
        public Func<int, int, bool> IsOfMonument { get; set; } = (_, _) => false;

        /// <summary>Another step. There is only one at a time.</summary>
        public void Advance()
        {
            if (_city.Scenario.Epicenter is not { } center) return;
            foreach (var each in _city.Events.All)
                if (each.Kind == EventKind.Earthquake && (IsTime(each) ? Begin(each, center) : Go(each))) return;
        }

        private bool IsTime(ScenarioEvent each) => each.State == EventState.New && (each.Trigger & NotByDate) == 0
            && _city.Scenario.StartYear + each.Year == _city.CurrentYear && each.Month == _city.CurrentMonth;

        private bool Begin(ScenarioEvent quake, (int X, int Y) center)
        {
            (quake.IsActive, quake.State, quake.QuakeSteps, quake.QuakeWait) = (true, Shaking, 0, 0);
            quake.Trigger |= EventTrigger.Spent;
            for (int i = 0; i < Cracks; i++) quake.SetCrack(i, center);
            Open(center);
            Began?.Invoke(quake, center);
            return true;
        }

        private const EventState Shaking = EventState.Asked, Finished = EventState.Overdue;

        private bool Go(ScenarioEvent quake)
        {
            if (!quake.IsActive || quake.State != Shaking) return false;
            if (++quake.QuakeWait < quake.QuakePace) return false;
            quake.QuakeWait = 0;
            if (++quake.QuakeSteps >= Math.Max(1, quake.Amount) * StepsPerStrength) (quake.State, quake.IsActive) = (Finished, false);

            var (crack, x, y) = Ways[scene.Random.Next(Ways.Length)];
            var from = quake.CrackAt(crack);
            var to   = scene.Map.ClosestInside(from.X + x, from.Y + y);
            if (!Rifts.CanOpen(scene.Map, to) || IsOfMonument(to.X, to.Y)) return false;
            quake.SetCrack(crack, to);
            Open(to);
            return true;
        }

        private void Open((int X, int Y) at)
        {
            if (!Rifts.CanOpen(scene.Map, at) || IsOfMonument(at.X, at.Y)) return;
            if (_city.BuildingAt(at.X, at.Y) is > 0 and var id) fires.Raze(_city.Building(id));
            scene.SetCell(at, Rifts.Open(scene.Map, at));
            foreach (var next in Rifts.Beside(scene.Map, at).ToArray()) scene.SetCell(next, Rifts.Open(scene.Map, next));
            scene.JoinWalls([at]);
            Opened?.Invoke(at);
        }
    }
}
