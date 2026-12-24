using Godot;
using Pharaoh.Core.Formats.Util;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.Core;

/// <summary>
/// Autoload singleton that manages family save folders and .dat files.
/// Save layout mirrors the original Pharaoh game:
///   user://Save/&lt;FamilyName&gt;/   — folder for .sav game saves
///   user://Save/&lt;FamilyName&gt;.dat — family progress file (19,100 bytes)
/// The family list is built by scanning user://Save/ for subdirectories.
/// </summary>
public partial class SaveManager : Node
{
    public static SaveManager Instance { get; private set; }

    private const string SaveRoot = "user://Save";

    public override void _Ready()
    {
        Instance = this;
        DirAccess.MakeDirRecursiveAbsolute(SaveRoot);
    }

    // Returns all family names, sorted alphabetically.
    public string[] GetFamilies()
    {
        var dirs = DirAccess.GetDirectoriesAt(SaveRoot);
        System.Array.Sort(dirs, System.StringComparer.OrdinalIgnoreCase);
        return dirs;
    }

    public bool FamilyExists(string name) =>
        DirAccess.DirExistsAbsolute(FolderPath(name));

    // Full paths of the family's .sav files, sorted by name.
    public static string[] GetSaves(string name) =>
        GameFiles.List(ProjectSettings.GlobalizePath(FolderPath(name)), ".sav");

    // Where a game of the family is saved. The folder is created if it is missing.
    public static string SavePath(string family, string name)
    {
        DirAccess.MakeDirRecursiveAbsolute(FolderPath(family));
        return ProjectSettings.GlobalizePath($"{FolderPath(family)}/{name}.sav");
    }

    public static bool FamilyHasSaves(string name) => GetSaves(name).Length > 0;

    // Family progress (.dat), or empty if it does not exist.
    public static byte[] ReadProgress(string name) => ReadBytes(DatPath(name));

    public static ScoreEntry[] ReadHighScores() => HighScores.Parse(ReadBytes($"{SaveRoot}/highscore.jas"));

    // Creates the save folder and zeroed .dat for a new family.
    // Returns false if the name is invalid or the family already exists.
    public bool AddFamily(string name)
    {
        if (!FamilyName.IsValid(name) || FamilyExists(name))
            return false;

        DirAccess.MakeDirRecursiveAbsolute(FolderPath(name));

        using var file = FileAccess.Open(DatPath(name), FileAccess.ModeFlags.Write);
        file.StoreBuffer(PlayerDat.CreateEmpty());

        return true;
    }

    // Removes the save folder and .dat for the named family.
    // Returns false if the family does not exist.
    public bool DeleteFamily(string name)
    {
        if (!FamilyExists(name))
            return false;

        DeleteDirRecursive(FolderPath(name));
        DeleteFileIfExists(DatPath(name));

        return true;
    }

    // --- helpers ---

    private static byte[] ReadBytes(string path) =>
        FileAccess.FileExists(path) ? FileAccess.GetFileAsBytes(path) : [];

    private static string FolderPath(string name) => $"{SaveRoot}/{name}";
    private static string DatPath(string name)    => $"{SaveRoot}/{name}.dat";

    private static void DeleteDirRecursive(string path)
    {
        var dir = DirAccess.Open(path);
        if (dir == null) return;

        dir.ListDirBegin();
        var entry = dir.GetNext();
        while (entry != string.Empty)
        {
            if (entry != "." && entry != "..")
            {
                var full = $"{path}/{entry}";
                if (dir.CurrentIsDir())
                    DeleteDirRecursive(full);
                else
                    DirAccess.RemoveAbsolute(full);
            }
            entry = dir.GetNext();
        }
        dir.ListDirEnd();

        DirAccess.RemoveAbsolute(path);
    }

    private static void DeleteFileIfExists(string path)
    {
        if (FileAccess.FileExists(path))
            DirAccess.RemoveAbsolute(path);
    }
}
