using System.Collections.Generic;

namespace Pharaoh.Core.GameData
{
    /// <summary>The messages of Pharaoh_MM.txt that explain each part of the city.</summary>
    public static class HelpTopics
    {
        public const int About = 0, Contents = 10, Roads = 57, People = 42, Houses = 56, Forts = 37;

        // Each topic with the types of building that it explains.
        private static readonly (int Topic, int[] Types)[] Buildings =
        [
            (1, [114]), (2, [70]), (3, [71]), (4, [72, 73]), (8, [199]), (58, [82, 136]), (59, [8, 90]), (60, [111]), (61, [180]), (62, [92]),
            (63, [49]), (64, [206]), (65, [46]), (66, [47]), (67, [60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 140, 141, 142, 143, 144, 211, 212]),
            (68, [51]), (69, [213]), (70, [53]), (71, [31]), (72, [30]), (73, [33]), (74, [32]), (75, [34, 35, 36]), (76, [184]), (77, [187, 188, 189]),
            (78, [77, 78, 79]), (79, [38, 39, 41, 42, 43]), (80, [86]), (81, [81]), (82, [74]), (83, [75]), (84, [76]), (85, [169, 173, 202]),
            (86, [55]), (88, [94, 95]), (89, [102]), (90, [103, 104, 105, 196]), (91, [100, 101, 224]), (92, [109]), (93, [161, 217]), (94, [108, 195]),
            (95, [106, 107, 216, 221]), (96, [110]), (97, [203]), (98, [112, 205]), (99, [113]), (355, [99, 167]), (356, [182]), (357, [181]), (358, [138]),
            (359, [115]), (360, [194]), (361, [162]), (362, [210]), (363, [177, 178, 179]), (364, [204]), (366, [209]), (368, [222]), (372, [207, 208]),
            (470, [233]), (472, [231]), (473, [232]), (478, [229, 234, 235, 236]), (479, [226]), (481, [225]), (482, [227]), (487, [228]), (492, [230]),
        ];
        private static readonly Dictionary<int, int> TopicOf = new();

        // By the number of the monument in the texts: bent, brick, true and stepped pyramids, and mastabas.
        private static readonly (int Topic, int First, int Last)[] Monuments = [(54, 1, 2), (55, 3, 6), (38, 7, 7), (375, 8, 12), (38, 13, 17), (371, 18, 20)];

        private static readonly int[] Overseers = [20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 373];

        static HelpTopics()
        {
            foreach (var (topic, types) in Buildings)
                foreach (int type in types) TopicOf[type] = topic;
        }

        /// <summary>The table of contents, if nothing explains the building.</summary>
        public static int OfBuilding(int type) => TopicOf.GetValueOrDefault(type, Contents);

        public static int OfMonument(int number)
        {
            foreach (var (topic, first, last) in Monuments)
                if (number >= first && number <= last) return topic;
            return Contents;
        }

        /// <summary>The overseer that a message leads to, by the place in the menu, or null.</summary>
        public static int? OverseerOf(int message) => message switch
        {
            113 or 118 or 119 or (>= 122 and <= 129) => 1, // of the military
            130               => 2, // of politics
            135 or 136 or 309 or 314 => 0, // of the workers
            301 or 302 or 303 => 6, // of health
            _                 => null,
        };

        /// <summary>By the place of the overseer in the menu.</summary>
        public static int OfOverseer(int overseer) => Overseers[overseer];
    }
}
