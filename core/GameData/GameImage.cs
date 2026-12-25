using System.Collections.Generic;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>An image by .sg3 file (without extension) and index in it, as in vfs:// addresses.</summary>
    public readonly record struct GameImage(string Archive, int Index)
    {
        /// <summary>The files of the temple complexes, in the order of the gods. They share their numbers.</summary>
        internal static readonly string[] Complexes = ["Temple_nile", "Temple_ra", "Temple_ptah", "Temple_seth", "Temple_bast"];
        private static readonly string[] MonumentFiles = ["bent_pyramid", "mudbrick_pyramid", "stepped_pyramid", "Pyramid", "mastaba"];

        /// <summary>The file with the images of the first of these monuments that has one. They share their numbers too.</summary>
        internal static string MonumentsOf(IEnumerable<int> asked) =>
            asked.Select(FileOf).FirstOrDefault(file => file != null) ?? "Pyramid";
        private static string? FileOf(int monument) => monument switch
        {
            1 or 2          => MonumentFiles[0],
            >= 3 and <= 7   => MonumentFiles[1],
            >= 8 and <= 12  => MonumentFiles[2],
            >= 13 and <= 17 => MonumentFiles[3],
            >= 18 and <= 20 => MonumentFiles[4],
            _               => null,
        };

        /// <summary>
        /// Stands for the files that the sphinxes, the obelisks, the sun temples and the mausoleums share: here the index
        /// is the place among the images of all of them.
        /// </summary>
        internal const string Site = "site";
        private const int SiteFirst = 15768, SitePieces = 4, ImagesOfPiece = 2, FirstOfFile = 200;

        /// <summary>The files of the pieces of a site, as it is when the works begin, and of its ground.</summary>
        internal static string[] SiteOf(IEnumerable<int> asked)
        {
            string[] sphinx = ["sphinx1a", "sphinx1b", "sphinx1c", "sphinx1d"];
            return asked.FirstOrDefault(monument => monument is >= 21 and <= 27) switch
            {
                22 or 23                       => [.. sphinx.Select((file, piece) => Obelisk.Numbered(asked.ElementAtOrDefault(piece))?.FileAt(Obelisk.Unbuilt) ?? file), "obelisk_extra"],
                SunTemple.Number               => [.. sphinx.Select((file, piece) => asked.ElementAtOrDefault(piece) == SunTemple.Number ? SunTemple.RoughFile : file), "sun_temple_extra"],
                var number and >= 25           => [.. Enumerable.Range(0, SitePieces).Select(piece => Mausoleum.Numbered(number)!.FileAt(piece, 0)), Mausoleum.Numbered(number)!.Extra],
                _                              => [.. sphinx, asked.Contains(AlexandrianMonument.Library.Number) ? Mausoleum.All[0].Extra : "sphinx_extra"], // the one before is there
            };
        }

        /// <summary>The obelisk, or that of a sun temple, that has this place among the monuments of the scenario.</summary>
        internal static GameImage OfSite(int place) => new(Site, place * ImagesOfPiece);
        /// <summary>The opposite of <see cref="In"/>: an image of one of the files of a site, given its place among them.</summary>
        internal static GameImage OfSite(int file, int index) => new(Site, file * ImagesOfPiece + index - FirstOfFile);

        /// <summary>The image in its own file, of one of a site.</summary>
        internal GameImage In(string[] site) => Index < SitePieces * ImagesOfPiece
            ? new(site[Index / ImagesOfPiece], FirstOfFile + Index % ImagesOfPiece)
            : new(site[SitePieces], FirstOfFile + Index - SitePieces * ImagesOfPiece);

        /// <summary>
        /// The number that an image of an old file has now. The monuments came before the sites and the complexes, and there
        /// were more images before those of the expansion.
        /// </summary>
        internal static long Renumbered(long old) => old switch
        {
            >= OldMonument and < OldSite     => old - OldMonument + 23936,
            >= OldSite and < OldEmpire       => old - (OldSite - OldMonument),
            _                                => RenumberedExpansion(old),
        };
        internal static long RenumberedExpansion(long old) => old is >= OldExpansion and < OldExpansion + 700 ? old - 152 : old;
        private const int OldMonument = 15768, OldSite = 15996, OldEmpire = 16058, OldExpansion = 23388;

        // The original numbers the images of all files in sequence, and the maps store that number.
        // These are the files the maps use: first and last number, and what is missing to get the index.
        private static readonly (string Archive, int First, int Last, int Offset)[] Archives =
        [
            ("Pharaoh_General", 11907, 14452, 11707),
            ("Pharaoh_Terrain", 14453, 15767, 14253),
            ("Expansion",       23236, 23935, 23036),
            // The images of the monument of the city, over the last ones of the file before.
            ("mastaba",         23936, 24163, 23736),
            // The four great pieces and the ground of the site that the city has.
            (Site,              SiteFirst, 15791, SiteFirst),
            // The complex of the city.
            (Complexes[0],      15792, 15829, 15592),
            ("caesareum",       24164, 24172, 23964),
            ("LtHouse",         24173, 24183, 23973),
            ("LibMaina",        24184, 24185, 23984),
            ("LibMainb",        24186, 24187, 23986),
            ("LibMainc",        24188, 24189, 23988),
            ("LibExtra",        24190, 24216, 23990),
            ("MausCarryover",   24217, 24225, 24017),
            ("TombThut",        24226, 24386, 24026),
            ("AbuSimbel",       24387, 24456, 24187),
            ("TombTut",         24457, 24641, 24257),
            ("TombSeti",        24642, 24866, 24442),
            ("TombRam",         24867, 25139, 24667),
        ];

        /// <summary>Null if the number does not belong to one of the known files.</summary>
        public static GameImage? FromNumber(long number)
        {
            var found = Archives.FirstOrDefault(a => number >= a.First && number <= a.Last);
            return found.Archive == null ? null : new GameImage(found.Archive, (int)number - found.Offset);
        }

        /// <summary>The opposite of <see cref="FromNumber"/>. The file must be one of the known ones.</summary>
        public int ToNumber()
        {
            string archive = Complexes.Contains(Archive) ? Complexes[0] : MonumentFiles.Contains(Archive) ? "mastaba" : AlexandrianMonument.SharedFile(Archive) ?? Archive;
            return Index + Archives.First(a => a.Archive == archive).Offset;
        }

        // Open water: 6 frames in Pharaoh_Terrain, interleaved with the shores, which are still.
        private const int WaterFirst  = 1057;
        private const int WaterStep   = 15;
        private const int WaterFrames = 6;

        /// <summary>The frames of the animation starting at this image, or just the image if it is not animated.</summary>
        public IReadOnlyList<GameImage> Frames()
        {
            int offset = Index - WaterFirst;
            if (Archive != "Pharaoh_Terrain" || offset < 0 || offset % WaterStep != 0 || offset / WaterStep >= WaterFrames) return [this];

            int start = offset / WaterStep;
            return Enumerable.Range(start, WaterFrames)
                .Select(frame => new GameImage("Pharaoh_Terrain", WaterFirst + frame % WaterFrames * WaterStep)).ToArray();
        }

        public static bool IsTerrain(long number) => FromNumber(number) is { Archive: "Pharaoh_Terrain" };
    }
}
