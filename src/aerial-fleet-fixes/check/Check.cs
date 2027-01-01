// Installs the plugin over the real Aerial Fleet, outside the game, and asks the mod for its armour. run.sh stubs Unity's native calls first.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using AerialFleetFixes;
using HarmonyLib;
using UnityEngine;

static class Check
{
    static int failures;

    static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string file = Path.GetFullPath(Path.Combine("lib", new AssemblyName(e.Name).Name + ".dll"));
            return File.Exists(file) ? Assembly.LoadFrom(file) : null;
        };
        Assembly mod = Assembly.LoadFrom(Path.GetFullPath(args[0]));
        Armour(mod);
        Places(mod);
        LaunchHall(mod);
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    static Type modules, kinds;

    /// <summary>The armour that the mod gives a part of one of the two ships.</summary>
    static ArmorProperties Ask(string method, string ship, params object[] rest) =>
        (ArmorProperties)AccessTools.DeclaredMethod(modules, method).Invoke(null, new[] { Enum.Parse(kinds, ship) }.Concat(rest).ToArray());

    static void Armour(Assembly mod)
    {
        modules = mod.GetType("AerialFleetEscorts.EscortModules", true);
        kinds = mod.GetType("AerialFleetEscorts.EscortKind", true);
        string[] ships = { "Kottos", "Gyges" };
        var hull = ships.Select(ship => Ask("EscortHullArmor", ship, "Hull")).ToArray();
        var gun = ships.Select(ship => Ask("EscortSubsystemArmor", ship, false, false)).ToArray();

        var harmony = new Harmony("check");
        Toughness.Install(harmony, mod, 1f);
        That(!harmony.GetPatchedMethods().Any(), "at 1 nothing is changed");
        Toughness.Install(harmony, mod, 4f);
        for (int i = 0; i < ships.Length; i++)
        {
            ArmorProperties now = Ask("EscortHullArmor", ships[i], "Hull"), engine = Ask("EscortSubsystemArmor", ships[i], true, false), gunNow = Ask("EscortSubsystemArmor", ships[i], false, false);
            That(now.blastTolerance == hull[i].blastTolerance * 4f && now.pierceTolerance == hull[i].pierceTolerance * 4f && now.blastArmor == hull[i].blastArmor,
                $"{ships[i]}: a hull section takes four times the damage ({hull[i].blastTolerance} to {now.blastTolerance})");
            That(Math.Abs(engine.blastTolerance - 150f) < 0.01f, $"{ships[i]}: an engine bank is as tough as one of the Aigaion's engines");
            That(gunNow.blastTolerance == gun[i].blastTolerance, $"{ships[i]}: its weapons are as easy to shoot off as before");
        }
        MethodInfo cookoff = AccessTools.DeclaredMethod(mod.GetType("AerialFleetEscorts.EscortDetonations", true), "ApplyControlledInternalDamage");
        var loss = new object[] { 22f };
        Harmony.GetPatchInfo(cookoff).Prefixes.Single().PatchMethod.Invoke(null, loss);
        That((float)loss[0] == 5.5f, "a launcher that blows up costs its section 5.5 instead of 22 of 100 hit points");
    }

    static void Places(Assembly mod)
    {
        // The mod's constants are compiled into its code, but their names stay in its class.
        Type launch = mod.GetType("P1112.CarrierLaunch", true);
        string[] theirs = launch.GetFields(BindingFlags.NonPublic | BindingFlags.Static).Where(one => one.IsLiteral).Select(one => one.GetRawConstantValue()).OfType<string>().ToArray();
        string[] ours = { Deck.HeloPort, Deck.HeloStarboard, Deck.FixedPort, Deck.FixedStarboard, Deck.HeavyCenter };
        That(ours.All(theirs.Contains), "the mod's catapults and helipads have the names we look for");
        That(Deck.Fits(Deck.FixedPort, 13f, false) && Deck.Fits(Deck.FixedStarboard, 25.9f, false) && !Deck.Fits(Deck.FixedPort, 26f, false), "fighters start from the side catapults");
        That(Deck.Fits(Deck.HeavyCenter, 26f, false) && Deck.Fits(Deck.HeavyCenter, 58f, false) && !Deck.Fits(Deck.HeavyCenter, 58.1f, false) && !Deck.Fits(Deck.HeavyCenter, 13f, false),
            "bombers up to 58 m wide start from the middle one");
        That(Deck.Fits(Deck.HeloPort, 15f, true) && !Deck.Fits(Deck.FixedPort, 15f, true) && !Deck.Fits(Deck.HeloStarboard, 15f, false) && !Deck.IsPlace("P1112_SpawnHeloCenter"),
            "only helicopters use the helipads, and the Tarantula's own stays as it is");
        var harmony = new Harmony("check.deck");
        Deck.Install(harmony);
        That(harmony.GetPatchedMethods().Count() == 2, "the lists are completed when somebody asks for them");
    }

    /// <summary>Cuts the hall out of the mod's own hull and looks at every bay.</summary>
    static void LaunchHall(Assembly mod)
    {
        var harmony = new Harmony("check.hall");
        HallLights.Install(harmony, mod);
        That(harmony.GetPatchedMethods().Count() == 1, "the mod still hangs its lamps where we look for them");
        string resource = mod.GetManifestResourceNames().Single(one => one.EndsWith("P1112.P1112.airframe.gz", StringComparison.Ordinal));
        var sections = new HashSet<string>();
        var floor = new double[Hall.Bays];
        double before = 0, after = 0, outside = 0;
        bool tidy = true;
        using (var reader = new BinaryReader(new GZipStream(mod.GetManifestResourceStream(resource), CompressionMode.Decompress)))
        {
            reader.ReadChars(4);
            for (int left = reader.ReadInt32(); left > 0; left--)
            {
                string name = reader.ReadString();
                sections.Add("P1112_Part_" + name);
                for (int state = 0; state < 2; state++)
                    for (int surfaces = reader.ReadInt32(); surfaces > 0; surfaces--)
                    {
                        reader.ReadString();
                        int count = reader.ReadInt32();
                        var positions = new Vector3[count];
                        var normals = new Vector3[count];
                        var uvs = new Vector2[count];
                        for (int i = 0; i < count; i++)
                        {
                            positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                            normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                            uvs[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        }
                        var triangles = new int[reader.ReadInt32()];
                        for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadInt32();
                        if (state > 0 || !HallLights.IsSection("P1112_Part_" + name)) continue;
                        Hall.Parts parts = Hall.Cut(positions, normals, uvs, triangles);
                        before += Area(triangles.Select(i => positions[i]).ToList());
                        outside += Area(parts.Rest.Select(one => one.Position).ToList())
                            + Area(parts.Untouched.SelectMany(i => new[] { positions[triangles[i]], positions[triangles[i + 1]], positions[triangles[i + 2]] }).ToList());
                        for (int bay = 0; bay < Hall.Bays; bay++)
                        {
                            List<Hall.Corner> piece = parts.Bay[bay];
                            after += Area(piece.Select(one => one.Position).ToList());
                            tidy &= piece.All(one => one.Position.z >= Hall.Start(bay) - 0.01f && one.Position.z <= Hall.End(bay) + 0.01f);
                            for (int i = 0; i < piece.Count; i += 3)
                                if (piece[i].Normal.y > 0.7f && piece[i].Position.y < -8f) floor[bay] += Area(piece.GetRange(i, 3).Select(one => one.Position).ToList());
                        }
                    }
            }
        }
        That(new[] { "Hull", "FlightDeck", "Bow" }.All(one => sections.Contains("P1112_Part_" + one)), "the mod's hull has the sections that we cut");
        That(Math.Abs(before - outside - after) < before * 0.0005, $"no piece is lost or doubled: {before:0} square metres, {after:0} of them in the hall");
        That(tidy, "every piece lies in its own bay");
        for (int bay = 0; bay < Hall.Bays; bay++)
        {
            int lamps = 2 * Hall.Rows.Count(row => Reach(row, Hall.Start(bay), Hall.End(bay)));
            That(floor[bay] > 500 && lamps >= 2 && lamps <= 4, $"bay {bay + 1}: {floor[bay]:0} square metres of floor, {lamps} lamps on it");
        }
    }

    /// <summary>Whether a lamp of this row lights the floor of a bay by more than a trace.</summary>
    static bool Reach(float row, float start, float end)
    {
        float along = Math.Max(0f, Math.Max(start - row, row - end)), down = Hall.LampY + 8.9f;
        return Math.Sqrt(along * along + down * down) < Hall.Range * 0.99f;
    }

    static double Area(List<Vector3> corners)
    {
        double area = 0;
        for (int i = 0; i < corners.Count; i += 3) area += Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).magnitude / 2;
        return area;
    }
}
