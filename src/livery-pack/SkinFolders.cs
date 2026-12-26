using System.IO;

namespace LiveryPack;

/// <summary>Copies livery folders. Folders that this plugin doesn't have are never touched.</summary>
internal static class SkinFolders
{
    /// <summary>The game's livery kit writes this file with a mark that changes with the picture.</summary>
    private const string Mark = "catalog_1.hash";

    /// <param name="spare">A folder on the same drive as <paramref name="to"/>, used while copying so that the game never sees half a livery.</param>
    /// <returns>How many were new or changed.</returns>
    internal static int Install(string from, string to, string spare)
    {
        if (!Directory.Exists(from)) return 0;
        Directory.CreateDirectory(to);
        int changed = 0;
        foreach (string folder in Directory.GetDirectories(from))
        {
            string target = Path.Combine(to, Path.GetFileName(folder));
            if (Same(folder, target)) continue;
            if (Directory.Exists(spare)) Directory.Delete(spare, true);
            Directory.CreateDirectory(spare);
            foreach (string file in Directory.GetFiles(folder)) File.Copy(file, Path.Combine(spare, Path.GetFileName(file)));
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(spare, target);
            changed++;
        }
        return changed;
    }

    private static bool Same(string folder, string target)
    {
        foreach (string file in Directory.GetFiles(folder))
        {
            var there = new FileInfo(Path.Combine(target, Path.GetFileName(file)));
            if (!there.Exists || there.Length != new FileInfo(file).Length) return false;
        }
        string mark = Path.Combine(folder, Mark);
        return !File.Exists(mark) || File.ReadAllText(mark) == File.ReadAllText(Path.Combine(target, Mark));
    }
}
