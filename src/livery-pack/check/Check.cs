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

            foreach ((string name, Theme theme) in new[]
            {
                ("BDF Navy Grey", Theme.Sea), ("PALA Matte Black", Theme.Night), ("BDF Matte Gray", Theme.Grey), ("PALA Desert Camo", Theme.Desert), ("Woodland Desert Camo", Theme.Desert),
                ("Southeast Asia camouflage, white belly", Theme.Woodland), ("BDF Low-Level Camo", Theme.Woodland), ("BDF Low-Vis Gray", Theme.Grey), ("USAF Have Glass", Theme.Grey), ("USAF Factory Teal", Theme.Show), ("Arctic White", Theme.Snow), ("Midnight Blue", Theme.Night),
                ("Boscali Pride", Theme.Show), ("Pink Digital", Theme.Show), ("Archer", Theme.Show), ("Primevan Royal Family", Theme.Show), ("Standard", Theme.Plain), ("PALAN Splinter", Theme.Sea), ("Matte Tangerine", Theme.Unknown),
                ("USAF Thunderbirds (Demo Team #1)", Theme.Show), ("Steel-Grey Amber Trim", Theme.Show), ("Gunship Charcoal Trim", Theme.Night), ("Obsidian Gold Ace", Theme.Show), ("Squadron Mono Emblem", Theme.Show),
                ("Monochrome Tail Naval", Theme.Show), ("Desert Mirage", Theme.Show), ("Desert Sand Tiger", Theme.Show), ("Tiger Stripe", Theme.Woodland), ("Desert Camo (Export Demo)", Theme.Desert),
                ("PALA • Red Mesa", Theme.Desert), ("Green Knight", Theme.Show), ("Moonlight", Theme.Show), ("Black Spine", Theme.Show), ("Gull Grey and White", Theme.Grey), ("Mobius 1", Theme.Unknown), ("USAF SEA Camo (Seymour Johnson SJ 813)", Theme.Woodland), ("Solar Amber", Theme.Show), ("PALA Distortion", Theme.Plain), ("JF-17 Standard (PALA)", Theme.Plain), ("C-31F Transport", Theme.Plain),
            })
                Expect(AiPaint.ThemeOf(name) == theme, $"\"{name}\" is {theme}");
            foreach ((string title, string folder, string whose) in new[]
            {
                ("BDF Two-Tone Navy (workshop)", null, "Boscali"), ("Boscali Air Force | 00-0001", null, "Boscali"), ("PALAN Blue", null, "Primeva"), ("Primeva Link Service", null, "Primeva"),
                ("Desert Watch (app data)", "MY_E9_Desert", "Boscali"), ("PALA Matte Black (app data)", "MY_YAL1_PALA", "Primeva"), ("Matte Gray", null, null), ("P-LINK Demonstrator", null, null),
            })
                Expect(AiPaint.OtherSide(title, folder, "Primeva") == (whose == "Boscali") && AiPaint.OtherSide(title, folder, "Boscali") == (whose == "Primeva") && !AiPaint.OtherSide(title, folder, ""),
                    $"\"{title}\" is {(whose == null ? "for both sides" : whose + "'s alone")}");

            Theme[] all = (Theme[])Enum.GetValues(typeof(Theme));
            foreach (Land land in Enum.GetValues(typeof(Land)))
            {
                var share = Enumerable.Range(0, 1000).Select(i => all[AiPaint.Pick(all, land, i / 1000.0)]).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
                Theme best = share.OrderByDescending(p => p.Value).First().Key;
                Expect(!share.ContainsKey(Theme.Show) && !share.ContainsKey(Theme.Unknown) && best == land switch { Land.Woodland => Theme.Woodland, Land.Snow => Theme.Snow, Land.Desert or Land.Highlands => Theme.Desert, _ => Theme.Sea }, $"{land}: mostly {best}, never a show paint");
            }
            Expect(AiPaint.Pick(new[] { Theme.Show, Theme.Desert }, Land.Snow, 0.99) == 1 && AiPaint.Pick(new[] { Theme.Show }, Land.Snow, 0.5) == -1, "a military paint for elsewhere beats a show paint, and show paint alone is left to the game");
            Expect(AiPaint.Pick(new[] { Theme.Show, Theme.Unknown, Theme.Desert }, Land.Snow, 0) == 2 && AiPaint.Pick(new[] { Theme.Show, Theme.Unknown }, Land.Snow, 0) == 1, "a name that says nothing comes after every military paint, but before a show paint");

            // The average colours around Heartland's airfields.
            foreach ((string field, int r, int g, int b, Land land) in new[]
            {
                ("North Boscali", 128, 128, 95, Land.Woodland), ("Maris", 118, 120, 85, Land.Woodland), ("K92", 133, 126, 93, Land.Woodland), ("Vigil Cay", 121, 127, 86, Land.Woodland),
                ("South Boscali", 115, 121, 82, Land.Woodland), ("Agrapol", 159, 131, 103, Land.Desert), ("Dustbowl", 178, 147, 120, Land.Desert), ("Sandrift", 192, 148, 119, Land.Desert),
            })
                Expect(AiPaint.LandOf(r / 255f, g / 255f, b / 255f) == land, $"{field} is {land}");

            var files = AiPaint.Read(File.ReadAllText(args[2]));
            var shipped = Picks.Read(File.ReadLines(args[0]));
            Expect(files.Count > 50 && files.Keys.All(k => k.StartsWith("MY_") || k.StartsWith("TAL_") || shipped.Contains(ulong.Parse(k))), $"all {files.Count} liveries for the computer's aircraft are in the pack");
            Expect(!files.ContainsValue(Theme.Show) && !files.ContainsValue(Theme.Plain) && !files.ContainsValue(Theme.Unknown), "each of them suits some land");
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
