using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>Statues come in 3 sizes, each of them with 4 styles that may face any of the 4 sides.</summary>
    internal static class Statues
    {
        private const int Styles = 4, Ways = 4;

        // The second half of the styles came with the expansion.
        private static readonly (int Type, int First, int FirstOfExpansion)[] Kinds =
            [(BuildingCatalog.SmallStatue, 2296, 834), (BuildingCatalog.MediumStatue, 2304, 826), (BuildingCatalog.LargeStatue, 2312, 818)];

        /// <summary>In the order the player goes through them: all the styles to one side, and then to the next.</summary>
        private static readonly Dictionary<int, GameImage[]> Looks = Kinds.ToDictionary(kind => kind.Type, kind => Enumerable.Range(0, Styles * Ways)
            .Select(look => (Style: look % Styles, Way: (look / Styles + 1) % Ways))
            .Select(look => look.Style < Styles / 2 ? new GameImage("Pharaoh_General", kind.First + look.Style * Ways + look.Way)
                : new GameImage("Expansion", kind.FirstOfExpansion + (look.Style - Styles / 2) * Ways + look.Way)).ToArray());

        public static IEnumerable<GameImage> Images => Looks.Values.SelectMany(looks => looks);

        public static bool Has(int type) => Looks.ContainsKey(type);

        /// <summary>What a statue looks like until the player turns it.</summary>
        public static GameImage FirstOf(int type) => Looks[type][0];

        /// <summary>What comes after an image.</summary>
        public static GameImage After(int type, GameImage image) => Looks[type][(System.Array.IndexOf(Looks[type], image) + 1) % Looks[type].Length];

        /// <summary>The kind of statue an image is of, and what the files say about how it looks: the style and, from 1, the side it faces.</summary>
        public static (int Type, int Look)? Find(GameImage? image)
        {
            foreach (var (type, looks) in Looks)
                if (image is { } known && System.Array.IndexOf(looks, known) is >= 0 and var at) return (type, at % Styles << 4 | (at / Styles + 2) % Ways);
            return null;
        }
    }
}
