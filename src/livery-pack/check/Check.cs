using System;
using System.IO;
using System.Linq;
using LiveryPack;

/// <summary>Runs the file work on real folders. Exits with 1 at the first surprise.</summary>
static class Check
{
    static int Main(string[] args)
    {
        string root = Path.Combine(Path.GetTempPath(), "livery-check-" + Guid.NewGuid()), from = root + "/from", to = root + "/to", spare = root + "/spare";
        try
        {
            void Skin(string at, string name, string mark, string picture)
            {
                Directory.CreateDirectory($"{at}/{name}");
                File.WriteAllText($"{at}/{name}/catalog_1.hash", mark);
                File.WriteAllText($"{at}/{name}/picture", picture);
            }
            int Install() => SkinFolders.Install(from, to, spare);

            Expect(Install() == 0, "nothing to install without a folder");
            Skin(from, "a", "1", "aaa"); Skin(from, "b", "1", "bbb"); Skin(to, "players", "9", "own");
            Expect(Install() == 2 && File.ReadAllText(to + "/a/picture") == "aaa", "both arrive");
            Expect(Install() == 0, "nothing is copied twice");
            Skin(from, "a", "2", "AAA");
            Expect(Install() == 1 && File.ReadAllText(to + "/a/picture") == "AAA", "a new picture of the same size replaces the old");
            File.Delete(to + "/b/picture");
            Expect(Install() == 1 && File.Exists(to + "/b/picture"), "a missing file is put back");
            Expect(File.ReadAllText(to + "/players/picture") == "own" && !Directory.Exists(spare), "the player's own livery stays, and nothing is left behind");

            string done = root + "/done", list = "# note\n11 Name\r\n22\n\n11 again\n33 x";
            Expect(Picks.Left(list, done).SequenceEqual(new ulong[] { 11, 22, 33 }), "the list is read once each");
            File.WriteAllText(done, "22\n");
            Expect(Picks.Left(list, done).SequenceEqual(new ulong[] { 11, 33 }), "what was done stays done");
            Expect(Picks.Left(File.ReadAllText(args[0]), done).Count == int.Parse(args[1]), "the shipped list has all its items");
            Console.WriteLine("All checks passed.");
            return 0;
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    static void Expect(bool fine, string what)
    {
        Console.WriteLine((fine ? "ok    " : "WRONG ") + what);
        if (!fine) Environment.Exit(1);
    }
}
