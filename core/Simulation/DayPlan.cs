using System;
using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// What is done in each step of the day: the works of a step, in the order they were given. A step of its own for each
    /// matter spreads the cost of a day.
    /// </summary>
    internal sealed class DayPlan
    {
        private readonly Dictionary<int, (string Name, Action Work)[]> _steps = [];

        /// <summary>The name tells the works apart.</summary>
        public void At(int step, string name, Action work) => _steps[step] = [.. _steps.GetValueOrDefault(step, []), (name, work)];

        public IReadOnlyList<string> NamesAt(int step) => _steps.GetValueOrDefault(step, []).Select(each => each.Name).ToArray();

        public void Run(int step)
        {
            if (!_steps.TryGetValue(step, out var works)) return;
            foreach (var (_, work) in works) work();
        }
    }
}
