using System;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Who moves each figure: of the rules that serve it, the first one registered. Every figure asks in every step, so the
    /// rules of each type are chosen only once, and nothing is allocated to find one.
    /// </summary>
    internal sealed class FigureMovers
    {
        private sealed record Rule(string Name, Action<Figure> Move, Func<Figure, bool>? When);

        private readonly Rule[][] _rules = new Rule[byte.MaxValue + 1][]; // the record has one byte for the type

        public FigureMovers() => Array.Fill(_rules, []);

        /// <summary>
        /// The types are asked now and never again; what may change during the game goes in <paramref name="when"/>. The name
        /// tells the rules apart.
        /// </summary>
        public void On(Func<int, bool> has, string name, Action<Figure> move, Func<Figure, bool>? when = null)
        {
            var rule = new Rule(name, move, when);
            for (int type = 0; type < _rules.Length; type++)
                if (has(type)) _rules[type] = [.. _rules[type], rule];
        }

        /// <summary>The name of the rule that moves the figure, or null if nobody does.</summary>
        public string? NameFor(Figure figure) => RuleFor(figure)?.Name;

        public void Move(Figure figure) => RuleFor(figure)?.Move(figure);

        private Rule? RuleFor(Figure figure)
        {
            foreach (var rule in _rules[figure.Type])
                if (rule.When == null || rule.When(figure)) return rule;
            return null;
        }
    }
}
