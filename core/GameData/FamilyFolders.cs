using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Pharaoh.Core.Formats.Util;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// The families in our folder of saves, and those that the original left in its own: a folder with the saved games
    /// and a .dat with the progress for each one. Those of the original are only read.
    /// </summary>
    public sealed class FamilyFolders(string own, string? original)
    {
        private const string SaveExtension = ".sav", ProgressExtension = ".dat";

        /// <summary>The names of all families, in alphabetical order.</summary>
        public string[] Names() => new[] { own, original }.SelectMany(FoldersIn).Select(folder => Path.GetFileName(folder)!)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();

        public bool Exists(string family) => FolderIn(own, family) != null || FolderIn(original, family) != null;

        /// <summary>If the family has a folder of ours, the one that may be deleted.</summary>
        public bool Owns(string family) => FolderIn(own, family) != null;

        /// <summary>If the saved game is ours, and may be deleted.</summary>
        public bool OwnsSave(string path) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(own) + Path.DirectorySeparatorChar);

        /// <summary>The saved games of the family, by name. Ours hides one of the original with the same name.</summary>
        public string[] Saves(string family) => new[] { own, original }.Select(root => FolderIn(root, family)).OfType<string>()
            .SelectMany(folder => GameFiles.List(folder, SaveExtension))
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .OrderBy(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase).ToArray();

        /// <summary>The file with the progress of the family, or null: ours as soon as there is one.</summary>
        public string? Progress(string family) => new[] { own, original }
            .Select(root => root == null ? null : GameFiles.FindIgnoreCase(root, family + ProgressExtension)).FirstOrDefault(path => path != null);

        private static string? FolderIn(string? root, string family) =>
            FoldersIn(root).FirstOrDefault(folder => string.Equals(Path.GetFileName(folder), family, StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<string> FoldersIn(string? root) => Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [];
    }
}
