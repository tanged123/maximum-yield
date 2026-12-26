// Runs the plugin on the real Gunmageddon and the game's code outside the game. run.sh stubs Unity's native calls first.
// Components don't work out there, so the gun itself can only be seen in the game.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using StonehengeDuel;

internal static class Check
{
    private static int failures;

    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            string name = new AssemblyName(e.Name).Name;
            return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name)
                ?? folders.Select(f => Path.GetFullPath(Path.Combine(f, name + ".dll"))).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        };
        Run(Assembly.LoadFrom(Path.GetFullPath(Path.Combine(folders[0], "Gunmaggedon.Runtime.dll"))),
            Assembly.LoadFrom(Path.GetFullPath(Path.Combine(folders[0], "Gunmageddon.R230NX5.Compatibility.dll"))));
        Console.WriteLine(failures == 0 ? "All checks passed" : failures + " checks FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void That(bool ok, string what)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failures++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run(Assembly mod, Assembly variants)
    {
        Type gun = mod.GetType("GunmageddonAudio.R230Controller", true);
        string problem = Duel.Install(new Harmony("check.duel"), gun);
        That(problem == null, "the plugin knows this version's gun" + (problem == null ? "" : ": " + problem));
        foreach (string method in new[] { "Eligible", "FixedUpdate", "ShotFired" })
            That(Harmony.GetPatchInfo(AccessTools.Method(gun, method))?.Postfixes.Any(p => p.owner == "check.duel") == true, "it follows " + method);
        That(Duel.Install(new Harmony("check.other"), typeof(string)) != null, "a gun that has changed is left alone");

        Type family = variants.GetType("Gunmageddon.R230NX5.RailgunFamily", true);
        string stonehenge = (string)AccessTools.Field(family, "Stonehenge").GetValue(null);
        That(Duel.IsMarked(stonehenge, "Stonehenge (duel)"), "a marked Stonehenge plays by the rules");
        That(!Duel.IsMarked(stonehenge, "Stonehenge") && !Duel.IsMarked(stonehenge, null), "an unmarked one doesn't");
        That(!Duel.IsMarked("Gunmaggedon_R230N", "Gun (duel)"), "other guns don't");

        That(Rules.MayAim(true, 700, 40000, 100, 0), "it aims at a player in the open");
        That(!Rules.MayAim(true, 599, 40000, 100, 0), "not at one below 600 m");
        That(!Rules.MayAim(true, 700, 11000, 100, 0), "not at one near a base of theirs");
        That(!Rules.MayAim(false, 700, 40000, 100, 0), "not at the computer's pilots");
        That(!Rules.MayAim(true, 700, 40000, 100, 101), "not while it rests after a shot");
        That(Rules.RestAfterShot(false) > 2 * Rules.RestAfterShot(true), "it rests longer without its fire control");

        object capacitor = AccessTools.Constructor(AccessTools.Field(gun, "capacitor").FieldType, new[] { typeof(int), typeof(double), typeof(double) })
            .Invoke(new object[] { 1, Rules.Charge, 20.0 });
        AccessTools.Method(capacitor.GetType(), "Tick").Invoke(capacitor, new object[] { 1, true, 100.0 });
        Func<double, bool> ready = now => (bool)AccessTools.Method(capacitor.GetType(), "Ready").Invoke(capacitor, new object[] { now });
        That(!ready(104.9) && ready(105.1), "the mod's own charge takes the five seconds that the radio promises");
    }
}
