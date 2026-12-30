using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>A sound of the city, and the cell it comes from. Those of soldiers and ships are also heard from far away.</summary>
    public readonly record struct CitySound(string File, float X, float Y, bool CarriesFar = false);

    /// <summary>What someone may be heard doing.</summary>
    internal enum Cry { Click, Attack, Death }

    /// <summary>
    /// Which file each thing sounds like. The original asks for some that it never came with, and nothing is heard then; two
    /// others are only misspelt in it, and here they are right.
    /// </summary>
    public static class CitySounds
    {
        private const string Folder = "Audio/Wavs/", Background = "Audio/Ambient/", Voices = "Audio/Voice/Walker/";
        private const int Around = 3; // cells to each side of the middle of the view, for the background

        public const string Demolition = Folder + "dig.wav", News = Folder + "fanfare1.wav";
        internal const string Fire = Folder + "fire.wav", Collapse = Folder + "crash.wav";

        // ---- Buildings

        // The sound of each place and, with this ending, the one it makes when the player asks about it.
        private const string Asked = "_r";

        private static readonly Dictionary<int, string> Places = new()
        {
            [30] = "music", [31] = "juggler", [32] = "bullfight", [33] = "dance", [34] = "music_school", [35] = "dance_school", [36] = "juggler_school",
            [38] = "plaza1", [41] = "statue1", [42] = "statue2", [43] = "statue3", [46] = "apothecary", [47] = "embalm", [49] = "dentist",
            [51] = "school_scribe", [53] = "school_scholar", [55] = "police", [71] = "granary1", [72] = "warehouse1", [73] = "storage",
            [74] = "shipyrd", [75] = "dock1", [76] = "fishwharf", [77] = "gov_man1", [78] = "gov_man2", [79] = "gov_man3", [81] = "eng",
            [86] = "taxfarm", [90] = "waterwheel", [92] = "well", [94] = "academy1", [95] = "barrack", [100] = "barleyfarm", [101] = "flaxfarm",
            [102] = "wheatfarm", [103] = "lettucefarm", [104] = "pomfarm", [105] = "chickfarm", [106] = "stone", [107] = "marble", [108] = "lumber",
            [109] = "clay", [110] = "brewery", [111] = "weaver", [112] = "weapon", [113] = "jewelry", [114] = "pottery", [115] = "lo_hunt",
            [136] = "ferry_land", [161] = "gold", [162] = "gem", [167] = "fireman", [169] = "wall3", [173] = "tower2", [177] = "lo_carpenter",
            [178] = "lo_brick", [179] = "lo_stone", [181] = "transwharf", [182] = "warwharf", [184] = "court", [187] = "palace1", [188] = "palace2",
            [189] = "palace3", [194] = "cowfarm", [195] = "reedfarm", [196] = "figfarm", [199] = "peasant", [203] = "paper", [204] = "brick",
            [205] = "chariot", [206] = "doctor", [216] = "granite", [217] = "gold", [221] = "stone", [224] = "flaxfarm",
        };

        private static readonly string[] Gods = ["osiris", "ra", "ptah", "seth", "bast"];

        private const int Temples = 60, Complexes = 65, Shrines = 140, Bazaar = 70, WaterSupply = 180, Zoo = 226;

        /// <summary>What a place sounds like now and then. Several files are as many chances.</summary>
        internal static string[] AmbientOf(int type) => type switch
        {
            BuildingCatalog.Garden => ["park1", "park2", "park3"],
            Bazaar      => ["market"],
            WaterSupply => ["well"],
            Zoo         => ["bullfight", "zoo_r"],
            >= 10 and <= 29 => ["housing"],
            _ when GodFrom(Temples, type) is { } god   => [$"tem_{god}_s"],
            _ when GodFrom(Complexes, type) is { } god => [$"tem_{god}_l"],
            _ when GodFrom(Shrines, type) is { } god   => [$"shr_{god}"],
            231 => ["artisans_r"],
            232 => ["lampmaker_r"],
            233 => ["paintmaker_r"],
            _   => Places.TryGetValue(type, out string? place) ? [place] : [],
        };

        internal static string? AskedOf(int type) => type switch
        {
            BuildingCatalog.Garden => "park_r",
            WaterSupply => "cistern_r",
            _ when (GodFrom(Temples, type) ?? GodFrom(Complexes, type) ?? GodFrom(Shrines, type)) is { } god => $"tem_{god}_r",
            Bazaar or Zoo => (type == Zoo ? "zoo" : "market") + Asked,
            231 or 232 or 233 => AmbientOf(type)[0],
            _ => Places.TryGetValue(type, out string? place) ? place + Asked : null,
        };

        private static string? GodFrom(int first, int type) => type >= first && type < first + Gods.Length ? Gods[type - first] : null;

        private static string FortOf(int soldiers) => soldiers switch { Army.Charioteer => "f_chariot", Army.Archer => "f_archer", _ => "f_infantry" };

        private static string[] SoundsAt(SavedCity city, int id)
        {
            var building = city.Building(id);
            return building.Type is Forts.Fort or Forts.Ground ? [FortOf(city.Company(building.Company).SoldierType)] : AmbientOf(building.Type);
        }

        /// <summary>What the building there does when the player asks about it.</summary>
        internal static string? AskedAt(SavedCity city, int x, int y)
        {
            if (!city.Map.Contains(x, y) || city.BuildingAt(x, y) is not (> 0 and var id)) return null;
            var building = city.Building(id);
            string? name = building.Type is Forts.Fort or Forts.Ground ? FortOf(city.Company(building.Company).SoldierType) + Asked : AskedOf(building.Type);
            return name == null ? null : Folder + name + ".wav";
        }

        // ---- The land

        /// <summary>One of the sounds of what is in the cell, if it has any.</summary>
        internal static string? SpotAt(SavedCity city, int x, int y, Func<int, int> pick)
        {
            if (!city.Map.Contains(x, y)) return null;
            if (city.BuildingAt(x, y) is > 0 and var id)
                return SoundsAt(city, id) is { Length: > 0 } sounds ? Folder + sounds[pick(sounds.Length)] + ".wav" : null;
            const int each = 7;
            string? land = city.Map.TerrainAt(x, y) switch
            {
                var tree when tree.HasFlag(Terrain.Tree) => "forest",
                var rock when rock.HasFlag(Terrain.Rock) => "rock",
                var water when water.HasFlag(Terrain.Water) && !water.HasFlag(Terrain.Unmapped) => "water",
                var meadow when meadow.HasFlag(Terrain.Meadow) => "farm",
                var plain when plain.HasFlag(Terrain.Floodplain) => "flood",
                _ => null,
            };
            return land == null ? null : $"{Folder}{land}{pick(each) + 1}.wav";
        }

        // Kinds of background, in the order that wins a draw.
        private enum Ground { Houses, Industry, Farms, Works, Desert, Meadow, Floodplain, Rock, Water, Plants }

        private static readonly (int Fewer, string File)[] Crowds =
            [(500, "HOUSING1"), (2000, "HOUSING2"), (5000, "HOUSING3"), (8000, "HOUSING4"), (int.MaxValue, "HOUSING5")];

        /// <summary>The background goes with what there is most of around the middle of the view.</summary>
        internal static string? BackgroundAt(SavedCity city, int x, int y)
        {
            var counts = new int[Enum.GetValues<Ground>().Length];
            for (int row = y - Around; row <= y + Around; row++)
                for (int column = x - Around; column <= x + Around; column++)
                    if (city.Map.Contains(column, row)) counts[(int)GroundAt(city, column, row)]++;
            if (counts.Max() == 0) return null;
            string? name = (Ground)Array.IndexOf(counts, counts.Max()) switch
            {
                Ground.Houses     => Crowds.First(crowd => city.Population < crowd.Fewer).File,
                Ground.Industry   => "industrial",
                Ground.Farms or Ground.Meadow => "MEADOW",
                Ground.Desert     => "DESERT",
                Ground.Floodplain => "floodplain",
                Ground.Rock       => "ROCK",
                Ground.Water      => "WATER",
                Ground.Plants     => "vegetation",
                _ => null, // the monuments are silent
            };
            return name == null ? null : $"{Background}{name}.mp3";
        }

        private static Ground GroundAt(SavedCity city, int x, int y)
        {
            if (city.BuildingAt(x, y) is > 0 and var id) return KindOf(city.Building(id).Type);
            var terrain = city.Map.TerrainAt(x, y);
            bool Has(Terrain any) => (terrain & any) != 0;
            return Has(Terrain.Water) && !Has(Terrain.Unmapped) ? Ground.Water
                : Has(Terrain.Rock) ? Ground.Rock
                : Has(Terrain.Meadow | Terrain.Groundwater) ? Ground.Meadow
                : Has(Terrain.Floodplain | Terrain.Marsh) ? Ground.Floodplain
                : Has(Terrain.Tree) ? Ground.Plants
                : Ground.Desert;
        }

        private static Ground KindOf(int type) => type switch
        {
            >= 71 and <= 76 or >= 106 and <= 115 or 136 or 161 or 162 or >= 177 and <= 179 or 181 or 182 or 204 or 205 or 217 or 221 or 231 => Ground.Industry,
            86 or >= 101 and <= 104 or 224 => Ground.Farms,
            >= 10 and <= 45 or 47 or 49 or 51 or 53 or 55 or 70 or >= 77 and <= 79 or 81 or 90 or 92 or 94 or 95 or >= 140 and <= 145
                or >= 151 and <= 160 or >= 167 and <= 173 or 184 or 206 or 226 => Ground.Houses,
            _ => Ground.Works,
        };

        // ---- People and animals

        private static readonly Dictionary<int, string> Animals = new()
        {
            [Hunting.Birds] = "bird", [Hunting.Ostrich] = "ostrich", [Hunting.Antelope] = "antelop", [Beasts.Crocodile] = "croc", [Beasts.Hyena] = "hyena", [Beasts.Hippopotamus] = "hippo",
            [Beasts.Asp] = "asp", [Beasts.Lion] = "lion", [Beasts.Scorpion] = "scorpion",
        };

        private const int Deaths = 8;

        internal static bool CarriesFar(int type) =>
            Army.IsSoldier(type) || Fighters.IsMissile(type) || type is Fighters.Bedouin or (>= FigureType.ForeignArcher and <= FigureType.ForeignCharioteer)
                or (>= FigureType.EgyptianInfantryman and <= FigureType.EgyptianCharioteer) || IsShip(type);

        private static bool IsShip(int type) => Navy.Has(type) || Fleets.Has(type);

        /// <summary>The bow, the spear or the wheels of who fights, or the voice of who dies. Most animals fight in silence.</summary>
        internal static string? Of(int type, Cry cry, Func<int, int> pick)
        {
            string? name = cry switch
            {
                Cry.Click => Animals.TryGetValue(type, out string? animal) ? animal + Asked : null,
                Cry.Death => type switch
                {
                    Army.Charioteer or Fighters.ForeignCharioteer or Fighters.EgyptianCharioteer => "chariot_die",
                    _ when Animals.TryGetValue(type, out string? animal) => animal + "die",
                    _ when IsShip(type) => "ship_die",
                    _ => $"die{pick(Deaths) + 1}",
                },
                _ => type switch
                {
                    Army.Archer or Fighters.ForeignArcher or Fighters.EgyptianArcher => "arch_atk",
                    Army.Infantryman or Fighters.ForeignInfantryman or Fighters.EgyptianInfantryman => "spear_atk",
                    Army.Charioteer or Fighters.ForeignCharioteer or Fighters.EgyptianCharioteer => "chariot_atk",
                    Sentries.Sentry => "sentry_atk",
                    FigureType.Protester or Crime.Constable or Fighters.Bedouin => "police_atk",
                    _ when IsShip(type) => "ship_arrow",
                    Beasts.Lion or Beasts.Asp or Beasts.Scorpion => Animals[type] + Asked,
                    _ => Animals.TryGetValue(type, out string? animal) ? animal + "atk" : null,
                },
            };
            return name == null ? null : Folder + name + ".wav";
        }

        /// <summary>The arrow of a hunter, by what it is for.</summary>
        internal static string ShotAt(int animal) => Folder + animal switch
        {
            Hunting.Birds   => "hunt_bird",
            Hunting.Ostrich => "hunt_ost_atk",
            _               => "hunt_ant_atk",
        } + ".wav";

        // ---- Voices

        private const int FirstVoice = 202, ZooKeepers = 309, Usual = 10;

        // By section of the texts. Those with the mark first have ten things to say about the city, and then those of their work.
        private const char Talks = '*';

        private static readonly string[] Speakers =
        [
            "Immigrant", "Emigrant", "vagrant", "thief", "disease", "*scribe", "hunt_ant", "hunt_ostrich", "hunt_bird", "fishing", "*worker", "*labor",
            "woodcutter", "reed", "carpenter", "brick", "stone", "*mkt_buyer", "mkt_seller", "marketboy", "cartpusher", "dockpusher", "barge", "caravan",
            "*juggler", "*musician", "*dancer", "*senet", "*priest_osiris", "*priest_ra", "*priest_ptah", "*priest_seth", "*priest_bast", "*teacher",
            "*library", "*water", "*dentist", "*doctor", "*embalmer", "apothecary", "*fireman", "*engineer", "*police", "*taxman", "*magistrate",
            "artisan", "robber", "warship", "transport", "CHARIOT", "guard",
        ];

        /// <summary>The voice of someone who says this line, or null if the line is not one of theirs.</summary>
        public static string? VoiceOf(GameTextLine text)
        {
            int speaker = text.Section - FirstVoice;
            string? name = text.Section == ZooKeepers ? "zookeeper" : speaker >= 0 && speaker < Speakers.Length ? Speakers[speaker] : null;
            if (name == null || text.Line < 0) return null;
            bool talks = name[0] == Talks;
            string line = talks && text.Line < Usual ? $"g{text.Line + 1:00}" : $"e{text.Line + 1 - (talks ? Usual : 0):00}";
            return $"{Voices}{name.TrimStart(Talks)}_{line}.wav";
        }
    }
}
