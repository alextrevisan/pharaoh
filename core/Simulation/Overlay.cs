using System.Collections.Generic;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What the map shows of the city. The numbers are lines of the section of texts with the names.</summary>
    public enum Overlay
    {
        Normal = 0, Religion = 4, Fire = 8, Damage = 9, Crime = 10,
        Entertainment = 11, Jugglers = 12, Musicians = 13, Dancers = 14, SenetPlayers = 15, Zookeepers = 16,
        Education = 17, Schools = 18, Libraries = 19, Dentists = 21, Physicians = 22, Apothecaries = 23, Mortuaries = 24,
        Taxes = 25, Bazaars = 26, Desirability = 27, Problems = 31, Disease = 43, Water = 45, Malaria = 48, Defenses = 49,
        Magistrates = 50, HiddenCliffs = 51,
    }

    /// <summary>The menu of overlays, in the order of the original.</summary>
    public static class OverlayMenu
    {
        public const int Names = 14; // text section

        /// <summary>The line with a name, and the overlays that it opens. Those without any are overlays themselves.</summary>
        public static readonly IReadOnlyList<(int Name, IReadOnlyList<Overlay> Items)> Entries =
        [
            ((int)Overlay.Normal, []),
            ((int)Overlay.Problems, []),
            ((int)Overlay.Water, []),
            (1, [Overlay.Fire, Overlay.Crime, Overlay.Disease, Overlay.Malaria, Overlay.Damage]),
            (3, [Overlay.Entertainment, Overlay.Jugglers, Overlay.Musicians, Overlay.Dancers, Overlay.SenetPlayers, Overlay.Zookeepers]),
            (5, [Overlay.Education, Overlay.Schools, Overlay.Libraries]),
            (6, [Overlay.Dentists, Overlay.Apothecaries, Overlay.Physicians, Overlay.Mortuaries]),
            (7, [Overlay.Taxes, Overlay.Bazaars, Overlay.Desirability, Overlay.Defenses, Overlay.Magistrates]),
            ((int)Overlay.Religion, []),
            ((int)Overlay.HiddenCliffs, []),
        ];
    }

    /// <summary>What the mouse tells over an overlay: lines of a section of texts, the first one after an amount if there is one.</summary>
    public readonly record struct OverlayTip(IReadOnlyList<int> Lines, int? Amount = null)
    {
        public const int Section = 66;
    }
}
