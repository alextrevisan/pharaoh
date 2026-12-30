using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The figures that the minimap marks: those who fight, those who steal and everything that sails.</summary>
    internal static class MinimapFigures
    {
        // Beasts that attack people: crocodiles, hyenas, hippopotamuses, asps, lions and scorpions.
        private static bool IsBeast(int type) => type is >= FigureType.Crocodile and <= FigureType.Hippopotamus or >= FigureType.Asp and <= FigureType.Scorpion;

        /// <summary>Null for the people that it does not show.</summary>
        internal static MinimapMark? MarkOf(int type) => type switch
        {
            _ when Fighters.IsEnemy(type) || Fleets.Has(type) => MinimapMark.Enemy,
            _ when IsBeast(type)                              => MinimapMark.Beast,
            _ when Army.IsSoldier(type) || Navy.Has(type)     => MinimapMark.Own,
            Crime.Thief or Ships.Ship or Fishing.Boat or Ferries.Boat => MinimapMark.Own,
            _ => null,
        };

        public static IEnumerable<((int X, int Y) At, MinimapMark Mark)> In(SavedCity city) =>
            from figure in city.Figures()
            where !figure.IsHidden
            let mark = MarkOf(figure.Type)
            where mark != null
            select (figure.At, mark.Value);
    }
}
