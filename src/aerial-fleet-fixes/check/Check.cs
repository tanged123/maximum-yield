// Installs the plugin over the real Aerial Fleet, outside the game, and asks the mod for its armour. run.sh stubs Unity's native calls first.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AerialFleetFixes;
using HarmonyLib;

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
}
